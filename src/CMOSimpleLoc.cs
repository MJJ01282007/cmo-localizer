using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CMOSimpleLoc
{
    /// <summary>
    /// 版本无关的 CMO 中文化注入器（池层 + 控件层双轨）。
    /// 池层：反射定位游戏运行时的 (List&lt;string&gt;, List&lt;int&gt;, byte[]) 字符串池，就地替换英文；
    /// 控件层：周期扫描 WinForms 控件树 / ToolStrip / MenuStrip，替换 Text 属性。
    /// 完全不依赖任何二进制偏移表，因此对 Build 1567 及 1900.x 通吃。
    /// </summary>
    public class LocalizerDM : AppDomainManager
    {
        static string baseDir;
        static string logPath;
        static Dictionary<string, string> exact = new Dictionary<string, string>(StringComparer.Ordinal);
        static List<KeyValuePair<string, string>> words = new List<KeyValuePair<string, string>>();
        static readonly object ioLock = new object();
        static volatile bool dictReady = false;

        static List<string> poolStrings = null;
        static int poolHits = 0;
        static int ctlHits = 0;

        static void Log(string s)
        {
            try
            {
                lock (ioLock)
                {
                    File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s + "\r\n", new UTF8Encoding(false));
                }
            }
            catch { }
        }

        public override void InitializeNewDomain(AppDomainSetup appDomainInfo)
        {
            baseDir = AppDomain.CurrentDomain.BaseDirectory;
            logPath = Path.Combine(baseDir, "CMOSimpleLoc.log");
            Log("=== InitializeNewDomain base=" + baseDir);
            try
            {
                Thread t = new Thread(Worker);
                t.IsBackground = true;
                t.Name = "CMOSimpleLoc.Worker";
                t.Start();
            }
            catch (Exception ex) { Log("thread start failed: " + ex.Message); }
        }

        // ---------------- 词典 ----------------

        static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[i + 1];
                    if (n == 'n') { sb.Append('\n'); i++; continue; }
                    if (n == 'r') { sb.Append('\r'); i++; continue; }
                    if (n == 't') { sb.Append('\t'); i++; continue; }
                    if (n == '\\') { sb.Append('\\'); i++; continue; }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        static void LoadDict()
        {
            string p = Path.Combine(baseDir, "exact.tsv");
            if (!File.Exists(p)) { Log("dict missing: " + p); return; }
            int lines = 0;
            using (StreamReader sr = new StreamReader(p, Encoding.UTF8))
            {
                string line;
                bool first = true;
                while ((line = sr.ReadLine()) != null)
                {
                    lines++;
                    if (first)
                    {
                        first = false;
                        if (line.StartsWith("#CMODICT")) continue;
                    }
                    if (line.Length == 0) continue;
                    if (line.StartsWith("#W\t"))
                    {
                        string[] a = line.Substring(3).Split('\t');
                        if (a.Length == 2)
                        {
                            string k = Unescape(a[0]);
                            if (k.Length > 0) words.Add(new KeyValuePair<string, string>(k, Unescape(a[1])));
                        }
                        continue;
                    }
                    if (line[0] == '#') continue;
                    string[] b = line.Split('\t');
                    if (b.Length != 2) continue;
                    string kk = Unescape(b[0]);
                    if (kk.Length == 0) continue;
                    exact[kk] = Unescape(b[1]);
                }
            }
            dictReady = true;
            Log("dict loaded lines=" + lines + " exact=" + exact.Count + " words=" + words.Count);
        }

        // ---------------- 文本工具 ----------------

        static bool HasCJK(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= 0x4E00 && c <= 0x9FFF) return true;
            }
            return false;
        }

        static int CountPlaceholders(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length - 1; i++)
            {
                if (s[i] == '{' && s[i + 1] >= '0' && s[i + 1] <= '9') n++;
            }
            return n;
        }

        static bool IsCodeLike(string s)
        {
            if (s.Length > 4000) return true;
            if (s.IndexOf("ScenEdit_", StringComparison.Ordinal) >= 0) return true;
            if (s.IndexOf("math.", StringComparison.Ordinal) >= 0) return true;
            if (s.IndexOf("string.", StringComparison.Ordinal) >= 0) return true;
            if (s.IndexOf("SELECT ", StringComparison.Ordinal) >= 0) return true;
            if (s.IndexOf("INSERT ", StringComparison.Ordinal) >= 0) return true;
            if (s.IndexOf("sqlite", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (s.IndexOf(":\\", StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        static bool Lookup(string s, out string zh)
        {
            zh = null;
            if (string.IsNullOrEmpty(s)) return false;
            if (HasCJK(s)) return false;
            if (exact.TryGetValue(s, out zh)) return true;

            string trimmed = s.Trim();
            if (trimmed.Length == 0 || trimmed.Length == s.Length) return false;
            string core;
            if (!exact.TryGetValue(trimmed, out core)) return false;

            int lead = 0;
            while (lead < s.Length && char.IsWhiteSpace(s[lead])) lead++;
            int trail = 0;
            while (trail < s.Length - lead && char.IsWhiteSpace(s[s.Length - 1 - trail])) trail++;
            zh = s.Substring(0, lead) + core + s.Substring(s.Length - trail);
            return true;
        }

        // 池层专用：跳过单词与内部标识符，避免破坏游戏内部逻辑（DataTable 列名 / 键名）
        static bool wpfTranslateEnabled = true;

        static readonly string[] PoolBlock = new string[] {
            "type","name","class","id","guid","status","value","count","unit","group",
            "mission","side","country","category","database","description","model",
            "year","month","day","hour","minute","second","time","date","speed","heading",
            "altitude","latitude","longitude","code","number","list","data","field",
            "column","table","row","ok","no","yes","cancel","none","other","all","max","min",
            "text","title","label","key","index","item","items","total","sum","first","last",
            "type/class","class/type","subtype","sub-type","designator","designation"
        };

        static bool LookupPool(string s, out string zh)
        {
            zh = null;
            if (string.IsNullOrEmpty(s)) return false;
            string t = s.Trim();
            if (t.Length == 0) return false;
            // 单词一律不翻（UI 单词由控件层精确处理），只翻多词短语
            if (t.IndexOf(' ') < 0) return false;
            string low = t.ToLowerInvariant();
            for (int i = 0; i < PoolBlock.Length; i++)
            {
                if (low == PoolBlock[i]) return false;
            }
            return Lookup(s, out zh);
        }
        // ---------------- 池层 ----------------

        static bool FindPool(out List<string> strList, out string typeName)
        {
            strList = null; typeName = null;
            Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
            for (int ai = 0; ai < asms.Length; ai++)
            {
                Type[] types;
                try { types = asms[ai].GetTypes(); }
                catch (ReflectionTypeLoadException rtle)
                {
                    types = rtle.Types;
                    if (types == null) continue;
                }
                catch { continue; }

                for (int ti = 0; ti < types.Length; ti++)
                {
                    Type t = types[ti];
                    if (t == null || !t.IsClass) continue;
                    FieldInfo fS = null, fO = null, fB = null;
                    FieldInfo[] fs;
                    try { fs = t.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public); }
                    catch { continue; }
                    for (int fi = 0; fi < fs.Length; fi++)
                    {
                        Type ft = fs[fi].FieldType;
                        if (ft == typeof(List<string>)) fS = fs[fi];
                        else if (ft == typeof(List<int>)) fO = fs[fi];
                        else if (ft == typeof(byte[])) fB = fs[fi];
                    }
                    if (fS == null || fO == null || fB == null) continue;

                    try
                    {
                        List<string> sl = fS.GetValue(null) as List<string>;
                        List<int> ol = fO.GetValue(null) as List<int>;
                        byte[] bb = fB.GetValue(null) as byte[];
                        if (sl == null || ol == null || bb == null) continue;
                        if (sl.Count < 100 || sl.Count != ol.Count || bb.Length < 10000) continue;

                        int printable = 0, sampled = 0;
                        for (int i = 0; i < sl.Count && sampled < 200; i += Math.Max(1, sl.Count / 200))
                        {
                            sampled++;
                            string v = sl[i];
                            if (string.IsNullOrEmpty(v)) continue;
                            bool ok = true;
                            for (int c = 0; c < v.Length; c++)
                            {
                                char ch = v[c];
                                if (ch < 32 && ch != '\r' && ch != '\n' && ch != '\t') { ok = false; break; }
                            }
                            if (ok) printable++;
                        }
                        if (sampled == 0 || printable * 2 < sampled) continue;

                        strList = sl; typeName = t.FullName;
                        return true;
                    }
                    catch { }
                }
            }
            return false;
        }

        static readonly HashSet<string> dumped = new HashSet<string>();

        static void DumpLong(string s)
        {
            lock (dumped)
            {
                if (dumped.Count > 30000) return;
                if (!dumped.Add(s)) return;
                try
                {
                    System.IO.File.AppendAllText(baseDir + "pooldump.txt",
                        s.Replace("\r", " ").Replace("\n", " ") + "\r\n", Encoding.UTF8);
                }
                catch { }
            }
        }

        static int ReplacePool(List<string> strList)
        {
            int hit = 0, skipCode = 0, skipPh = 0;
            lock (strList)
            {
                int n = strList.Count;
                for (int i = 0; i < n; i++)
                {
                    string s = strList[i];
                    if (string.IsNullOrEmpty(s)) continue;
                    if (HasCJK(s)) continue;

                    if (s.Length >= 100 && s.Length <= 6000 && s.IndexOf(' ') > 0) DumpLong(s);

                    string zh;
                    if (!LookupPool(s, out zh)) continue;
                    if (string.IsNullOrEmpty(zh) || string.Equals(s, zh, StringComparison.Ordinal)) continue;
                    if (IsCodeLike(s)) { skipCode++; continue; }
                    if (CountPlaceholders(s) != CountPlaceholders(zh)) { skipPh++; continue; }

                    strList[i] = zh;
                    hit++;
                }
            }
            if (hit > 0 || skipCode > 0)
            {
                Log("pool pass hit=" + hit + " skipCode=" + skipCode + " skipPh=" + skipPh + " size=" + strList.Count);
            }
            poolHits += hit;
            return hit;
        }

        // ---------------- 控件层 ----------------

        static bool fontPhase = false;

        static System.Drawing.Font MakeCjkFont(System.Drawing.Font src)
        {
            float sz = src != null ? src.Size : 9f;
            System.Drawing.FontStyle st = src != null ? src.Style : System.Drawing.FontStyle.Regular;
            string[] names = new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "SimSun" };
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    System.Drawing.Font f = new System.Drawing.Font(names[i], sz, st);
                    if (f.Name.IndexOf("YaHei", StringComparison.OrdinalIgnoreCase) >= 0
                        || f.Name.IndexOf("SimHei", StringComparison.OrdinalIgnoreCase) >= 0
                        || f.Name.IndexOf("SimSun", StringComparison.OrdinalIgnoreCase) >= 0)
                        return f;
                }
                catch { }
            }
            return src;
        }

        static bool IsCjkFont(System.Drawing.Font f)
        {
            if (f == null) return false;
            string n = f.Name;
            return n.IndexOf("YaHei", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("SimHei", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("SimSun", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("\u5fae\u8f6f", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static readonly HashSet<string> webDumped = new HashSet<string>();

        static void DumpWebTxt(string s)
        {
            lock (webDumped)
            {
                if (webDumped.Count > 30000) return;
                if (!webDumped.Add(s)) return;
                try
                {
                    System.IO.File.AppendAllText(baseDir + "weben.txt",
                        s.Replace("\r", " ").Replace("\n", " ") + "\r\n", Encoding.UTF8);
                }
                catch { }
            }
        }

        static void TranslateHtml(HtmlDocument doc, ref int hit)
        {
            HtmlElementCollection all;
            try { all = doc.All; } catch { return; }
            if (all == null) return;
            int n = 0;
            try { n = all.Count; } catch { return; }
            if (n > 20000) n = 20000;
            for (int i = 0; i < n; i++)
            {
                HtmlElement el;
                try { el = all[i]; } catch { continue; }
                if (el == null) continue;
                int cc = 0;
                try { cc = el.Children.Count; } catch { }
                if (cc != 0) continue;
                string it = null;
                try { it = el.InnerText; } catch { }
                if (string.IsNullOrEmpty(it)) continue;
                string t = it.Trim();
                if (t.Length < 4) continue;
                if (HasCJK(t)) continue;
                string zh;
                if (Lookup(t, out zh))
                {
                    try { el.InnerText = zh; hit++; } catch { }
                }
                else if (t.Length >= 12 && t.IndexOf(' ') > 0) DumpWebTxt(t);
            }
        }

        static void TranslateControlTree(Control c, ref int hit)
        {
            if (c == null) return;
            try
            {
                string t = c.Text;
                string zh;
                if (!string.IsNullOrEmpty(t) && Lookup(t, out zh)) { c.Text = zh; hit++; }
            }
            catch { }

            ToolStrip ts = c as ToolStrip;
            if (ts != null)
            {
                if (fontPhase && !IsCjkFont(ts.Font)) { try { ts.Font = MakeCjkFont(ts.Font); } catch { } }
                TranslateItems(ts.Items, ref hit);
            }
            else
            {
                try
                {
                    string cur = c.Text;
                    if (fontPhase && !string.IsNullOrEmpty(cur) && HasCJK(cur) && !IsCjkFont(c.Font))
                        c.Font = MakeCjkFont(c.Font);
                }
                catch { }
            }

            try
            {
                System.Windows.Forms.Integration.ElementHost eh = c as System.Windows.Forms.Integration.ElementHost;
                if (eh != null)
                {
                    System.Windows.DependencyObject wc = eh.Child as System.Windows.DependencyObject;
                    if (wc == null)
                    {
                        Log("EH " + eh.Name + " child=NULL");
                    }
                    else
                    {
                        Log("EH " + eh.Name + " child=" + wc.GetType().Name + " text=[" + WpfText(wc) + "]");
                        if (wpfDumps < 12)
                        {
                            wpfDumps++;
                            StringBuilder wsb = new StringBuilder("WPFTREE " + eh.Name + "\n");
                            int wb = 60;
                            DumpWpf(wc, 0, wsb, ref wb);
                            Log(wsb.ToString());
                        }
                        TranslateWpf(wc, ref hit);
                    }
                }
            }
            catch { }

            try
            {
                WebBrowser wb = c as WebBrowser;
                if (wb != null)
                {
                    HtmlDocument doc = null;
                    try { doc = wb.Document; } catch { }
                    if (doc != null && doc.Body != null) TranslateHtml(doc, ref hit);
                }
            }
            catch { }

            Control.ControlCollection kids = null;
            try { kids = c.Controls; } catch { }
            if (kids != null)
            {
                for (int i = 0; i < kids.Count; i++) TranslateControlTree(kids[i], ref hit);
            }
        }

        static int tsDumpCount = 0;

        static void TranslateToolStripsOf(Control c, ref int hit)
        {
            if (c == null) return;
            ToolStrip ts = c as ToolStrip;
            if (ts != null)
            {
                try
                {
                    if (tsDumpCount < 3)
                    {
                        StringBuilder sb2 = new StringBuilder("TSDUMP " + ts.Name + " n=" + ts.Items.Count);
                        for (int i = 0; i < ts.Items.Count && i < 20; i++)
                        {
                            sb2.Append(" |").Append(i).Append("=").Append(ts.Items[i].Text);
                            sb2.Append("{N=").Append(ts.Items[i].Name);
                            sb2.Append(" T=").Append(ts.Items[i].Tag);
                            sb2.Append(" TIP=").Append(ts.Items[i].ToolTipText);
                            sb2.Append(" S=").Append(ts.Items[i].DisplayStyle);
                            sb2.Append("}");
                        }
                        Log(sb2.ToString());
                        tsDumpCount++;
                    }
                    TranslateItems(ts.Items, ref hit);
                }
                catch { }
                return;
            }
            Control.ControlCollection kids = null;
            try { kids = c.Controls; } catch { }
            if (kids != null) for (int i = 0; i < kids.Count; i++) TranslateToolStripsOf(kids[i], ref hit);
        }

        static void TranslateItems(ToolStripItemCollection items, ref int hit)
        {
            for (int i = 0; i < items.Count; i++)
            {
                ToolStripItem it = items[i];
                try
                {
                    string t = it.Text;
                    string zh;
                    if (!string.IsNullOrEmpty(t) && Lookup(t, out zh)) { it.Text = zh; hit++; }
                    string cur2 = it.Text;
                    if (fontPhase && !string.IsNullOrEmpty(cur2) && HasCJK(cur2) && !IsCjkFont(it.Font))
                        it.Font = MakeCjkFont(it.Font);
                }
                catch { }
                ToolStripDropDownItem dd = it as ToolStripDropDownItem;
                if (dd != null)
                {
                    try
                    {
                        ToolStripDropDown ddn = dd.DropDown;
                        if (ddn != null)
                        {
                            if (!IsCjkFont(ddn.Font)) { try { ddn.Font = MakeCjkFont(ddn.Font); } catch { } }
                            foreach (ToolStripItem sub in ddn.Items)
                            {
                                try
                                {
                                    if (!string.IsNullOrEmpty(sub.Text) && !IsCjkFont(sub.Font))
                                        sub.Font = MakeCjkFont(sub.Font);
                                }
                                catch { }
                            }
                        }
                    }
                    catch { }
                    TranslateItems(dd.DropDownItems, ref hit);
                }
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr hWnd);

        static void TranslateWpfWindow(IntPtr hwnd, ref int hit)
        {
            System.Windows.Interop.HwndSource src = null;
            try { src = System.Windows.Interop.HwndSource.FromHwnd(hwnd); } catch { return; }
            if (src == null) return;
            System.Windows.DependencyObject rv = null;
            try { rv = src.RootVisual as System.Windows.DependencyObject; } catch { }
            if (rv == null) return;

            int[] box = new int[1];
            try
            {
                if (src.Dispatcher.CheckAccess())
                {
                    int x = 0;
                    TranslateWpf(rv, ref x);
                    box[0] = x;
                }
                else
                {
                    src.Dispatcher.Invoke(
                        new Action(delegate { int x = 0; TranslateWpf(rv, ref x); box[0] = x; }),
                        System.Windows.Threading.DispatcherPriority.Normal,
                        System.Threading.CancellationToken.None,
                        TimeSpan.FromMilliseconds(250));
                }
            }
            catch { }
            if (box[0] > 0) hit += box[0];
        }

        static int winDumps = 0;

        static void TranslateAllWindows(ref int hit)
        {
            uint mypid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            List<IntPtr> handles = new List<IntPtr>();
            EnumWindows(delegate(IntPtr h, IntPtr lp)
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == mypid) handles.Add(h);
                return true;
            }, IntPtr.Zero);

            for (int i = 0; i < handles.Count; i++)
            {
                IntPtr h = handles[i];
                StringBuilder cn = new StringBuilder(256);
                StringBuilder tt = new StringBuilder(512);
                GetClassName(h, cn, 256);
                GetWindowText(h, tt, 512);
                Control ctl = null;
                try { ctl = Control.FromHandle(h); } catch { }
                if (winDumps < 40)
                {
                    winDumps++;
                    Log("WIN " + h.ToInt64() + " cls=" + cn + " title=[" + tt + "] vis=" + IsWindowVisible(h) + " ctl=" + (ctl == null ? "NULL" : ctl.GetType().Name));
                }
                if (ctl != null)
                {
                    int h2 = 0;
                    TranslateControlTree(ctl, ref h2);
                    if (h2 > 0) { hit += h2; Log("WINHIT " + cn + " +" + h2); }
                }
                else
                {
                    int w2 = 0;
                    TranslateWpfWindow(h, ref w2);
                    if (w2 > 0) { hit += w2; Log("WPFWINHIT " + tt + " +" + w2); }
                }
            }
        }

        static int wpfDumps = 0;
        static bool ehLogged = false;

        static string WpfText(System.Windows.DependencyObject d)
        {
            try
            {
                System.Windows.Controls.TextBlock tb = d as System.Windows.Controls.TextBlock;
                if (tb != null) return tb.Text;
                System.Windows.Controls.ContentControl cc = d as System.Windows.Controls.ContentControl;
                if (cc != null) return cc.Content as string;
            }
            catch { }
            return "";
        }

        static void DumpWpf(System.Windows.DependencyObject d, int depth, StringBuilder sb, ref int budget)
        {
            if (d == null || budget <= 0 || depth > 25) return;
            budget--;
            string t = WpfText(d);
            if (!string.IsNullOrEmpty(t))
            {
                sb.Append(new string(' ', depth * 2));
                sb.Append(d.GetType().Name);
                sb.Append(" [");
                sb.Append(t);
                sb.Append("]\n");
            }
            int n = 0;
            try { n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); } catch { return; }
            for (int i = 0; i < n; i++)
            {
                System.Windows.DependencyObject ch = null;
                try { ch = System.Windows.Media.VisualTreeHelper.GetChild(d, i); } catch { }
                if (ch != null) DumpWpf(ch, depth + 1, sb, ref budget);
            }
        }

        static void TranslateWpf(System.Windows.DependencyObject d, ref int hit)
        {
            if (d == null) return;
            if (!wpfTranslateEnabled) return;
            System.Windows.Threading.Dispatcher disp = null;
            try { disp = d.Dispatcher; } catch { }
            if (disp != null && !disp.CheckAccess())
            {
                try
                {
                    disp.BeginInvoke(new Action(delegate
                    {
                        try
                        {
                            int h = 0;
                            int b = 40000;
                            TranslateWpf2(d, ref h, ref b, 0);
                        }
                        catch { }
                    }), System.Windows.Threading.DispatcherPriority.Background);
                }
                catch { }
                return;
            }
            int budget = 40000;
            TranslateWpf2(d, ref hit, ref budget, 0);
        }

        static void TranslateWpf2(System.Windows.DependencyObject d, ref int hit, ref int budget, int depth)
        {
            if (d == null || budget <= 0 || depth > 25) return;
            budget--;
            try
            {
                System.Windows.Controls.TextBlock tb = d as System.Windows.Controls.TextBlock;
                if (tb != null)
                {
                    string zh;
                    if (!string.IsNullOrEmpty(tb.Text) && Lookup(tb.Text, out zh)) { tb.Text = zh; hit++; }
                }
                System.Windows.Controls.ContentControl cc = d as System.Windows.Controls.ContentControl;
                if (cc != null)
                {
                    string s0 = cc.Content as string;
                    if (!string.IsNullOrEmpty(s0))
                    {
                        string zh2;
                        if (Lookup(s0, out zh2)) { cc.Content = zh2; hit++; }
                    }
                }
                System.Windows.Controls.HeaderedContentControl hcc = d as System.Windows.Controls.HeaderedContentControl;
                if (hcc != null)
                {
                    string hs = hcc.Header as string;
                    if (!string.IsNullOrEmpty(hs))
                    {
                        string zh3;
                        if (Lookup(hs, out zh3)) { hcc.Header = zh3; hit++; }
                    }
                }
                System.Windows.FrameworkElement fe = d as System.Windows.FrameworkElement;
                if (fe != null && !string.IsNullOrEmpty(fe.ToolTip as string))
                {
                    string zh4 = null;
                    if (Lookup((string)fe.ToolTip, out zh4)) { fe.ToolTip = zh4; hit++; }
                }
            }
            catch { }

            int n = 0;
            try { n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); } catch { n = 0; }
            for (int i = 0; i < n; i++)
            {
                System.Windows.DependencyObject ch = null;
                try { ch = System.Windows.Media.VisualTreeHelper.GetChild(d, i); } catch { }
                if (ch != null) TranslateWpf2(ch, ref hit, ref budget, depth + 1);
            }
        }

        static bool dumpedTree = false;

        static void DumpTree(Control c, int depth, StringBuilder sb, ref int budget)
        {
            if (budget <= 0) return;
            budget--;
            sb.Append(new string(' ', depth * 2));
            sb.Append(c.GetType().Name);
            sb.Append(" [");
            sb.Append(c.Text);
            sb.Append("]");
            if (c is ToolStrip)
            {
                sb.Append(" items=");
                sb.Append(((ToolStrip)c).Items.Count);
            }
            sb.Append("\n");
            foreach (Control ch in c.Controls) DumpTree(ch, depth + 1, sb, ref budget);
        }

        static int formsSeen = -1;

        static int treeDumps = 0;
        static readonly HashSet<string> dumpedForms = new HashSet<string>();

        static void TranslateForms()
        {
            FormCollection forms;
            try { forms = Application.OpenForms; }
            catch (Exception ex)
            {
                if (formsSeen != -2) { formsSeen = -2; Log("OpenForms error: " + ex.Message); }
                return;
            }
            if (forms == null) return;

            int cnt = forms.Count;
            if (cnt != formsSeen)
            {
                formsSeen = cnt;
                StringBuilder sb = new StringBuilder("OpenForms count=" + cnt + " ->");
                for (int i = 0; i < cnt; i++)
                {
                    try { sb.Append(" [" + i + "]" + forms[i].GetType().Name + ":" + forms[i].Text); }
                    catch { }
                }
                Log(sb.ToString());
                for (int q = 0; q < cnt; q++)
                {
                    Form fq = forms[q];
                    if (fq == null) continue;
                    string fnm = fq.GetType().Name;
                    if (dumpedForms.Contains(fnm)) continue;
                    if (treeDumps >= 10) continue;
                    treeDumps++; dumpedForms.Add(fnm);
                    StringBuilder ts = new StringBuilder("TREE " + fnm + "\n");
                    int budget = 200;
                    try { DumpTree(fq, 0, ts, ref budget); } catch { }
                    Log(ts.ToString());
                }
            }

            for (int i = 0; i < cnt; i++)
            {
                Form f = forms[i];
                if (f == null) continue;
                try
                {
                    if (!f.IsHandleCreated) continue;
                    if (f.InvokeRequired)
                    {
                        Form target = f;
                        f.BeginInvoke((MethodInvoker)delegate
                        {
                            int h = 0;
                            TranslateControlTree(target, ref h);
                            if (h > 0) ctlHits += h;
                        });
                    }
                    else
                    {
                        int h = 0;
                        TranslateControlTree(f, ref h);
                        if (h > 0) ctlHits += h;
                    }
                }
                catch { }
            }
        }

        // ---------------- 主循环 ----------------

        static void Worker()
        {
            try
            {
                Thread.Sleep(1500);
                LoadDict();
                if (!dictReady) return;

                int tick = 0;
                int lastSize = -1;
                int stable = 0;
                bool poolDone = false;
                long poolDoneAt = 0;
                int lastReplaced = 0;

                while (true)   // 常驻轮询，游戏运行期间持续翻译
                {
                    tick++;

                    if (poolStrings == null)
                    {
                        List<string> sl; string tn;
                        if (FindPool(out sl, out tn))
                        {
                            poolStrings = sl;
                            Log("pool found tick=" + tick + " type=" + tn + " size=" + sl.Count);
                        }
                    }

                    if (poolStrings != null && !poolDone)
                    {
                        int sz;
                        lock (poolStrings) { sz = poolStrings.Count; }
                        if (sz == lastSize) stable++; else { stable = 0; lastSize = sz; }
                        if (stable >= 40 && sz > 4000)   // 20 秒无增长且池已长满 => 加载完成
                        {
                            int h = ReplacePool(poolStrings);
                            poolDone = true;
                            lastReplaced = sz;
                            fontPhase = true;
                            poolDoneAt = DateTime.Now.Ticks;
                            Log("pool STABLE size=" + sz + " -> injected once hit=" + h);
                        }
                    }

                    if (poolDone && poolStrings != null)
                    {
                        int sz2;
                        lock (poolStrings) { sz2 = poolStrings.Count; }
                        if (sz2 > lastReplaced)
                        {
                            int h2 = ReplacePool(poolStrings);
                            lastReplaced = sz2;
                            if (h2 > 0) Log("pool grow size=" + sz2 + " -> hit=" + h2);
                        }
                    }

                    if (poolDone && tick % 4 == 0)
                    {
                        try
                        {
                            foreach (Form f in Application.OpenForms)
                            {
                                int th = 0;
                                TranslateToolStripsOf(f, ref th);
                            }
                        }
                        catch { }
                    }

                    if (poolDone && tick % 30 == 0) TranslateForms();
                    if (poolDone && tick % 30 == 0) { try { int wh = 0; TranslateAllWindows(ref wh); if (wh > 0) ctlHits += wh; } catch { } }

                    Thread.Sleep(500);
                }
                Log("worker end poolHits=" + poolHits + " ctlHits=" + ctlHits);
            }
            catch (Exception ex)
            {
                Log("worker error: " + ex);
            }
        }
    }
}

