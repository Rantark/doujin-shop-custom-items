using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Hshop.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomItems.Maker
{
    /// The editor's controls, in the colours of the shop PC.
    internal static class Kit
    {
        private static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out Color c) ? c : Color.magenta;
        public static readonly Color Berry = Hex("#C93469"), BerryDark = Hex("#A92456"), Ink = Hex("#2A1830"), Soft = Hex("#75536A"), Panel = Hex("#F9E7EC"), Pink = Hex("#F6DDE4"), Page = Hex("#FCF3F5"),
            Line = Hex("#E3B7C4"), Edge = Hex("#C98AA0"), Bad = Hex("#B3261E"), Good = Hex("#1F6B45"), White = Color.white, None = new Color(1, 1, 1, 0);

        public static T Pad<T>(this T e, float y, float x) where T : VisualElement { e.style.paddingTop = e.style.paddingBottom = y; e.style.paddingLeft = e.style.paddingRight = x; return e; }
        public static T Gap<T>(this T e, float top = 0, float right = 0, float bottom = 0, float left = 0) where T : VisualElement { e.style.marginTop = top; e.style.marginRight = right; e.style.marginBottom = bottom; e.style.marginLeft = left; return e; }
        public static T Round<T>(this T e, float r) where T : VisualElement { e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r; return e; }
        public static T Border<T>(this T e, float w, Color c) where T : VisualElement
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = w;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
            return e;
        }
        public static T Back<T>(this T e, Color c) where T : VisualElement { e.style.backgroundColor = c; return e; }
        public static T Size<T>(this T e, float w, float h) where T : VisualElement { e.style.width = w; e.style.height = h; return e; }
        public static T Put<T>(this T e, params VisualElement[] children) where T : VisualElement { foreach (VisualElement c in children) if (c != null) e.Add(c); return e; }
        public static void Show(this VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        public static bool Shown(this VisualElement e) => e.style.display != DisplayStyle.None;
        public static void Picture(this VisualElement e, Texture2D t, bool whole = false)
        {
            e.style.backgroundImage = t != null ? new StyleBackground(t) : new StyleBackground(StyleKeyword.None);
            e.style.backgroundSize = new BackgroundSize(whole ? BackgroundSizeType.Contain : BackgroundSizeType.Cover);
            e.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center); e.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            e.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        }

        public static VisualElement Col() => new VisualElement();
        public static VisualElement Row(bool wrap = false) { var e = new VisualElement(); e.style.flexDirection = FlexDirection.Row; e.style.alignItems = Align.Center; if (wrap) e.style.flexWrap = Wrap.Wrap; return e; }
        public static VisualElement Fill() { var e = new VisualElement(); e.style.flexGrow = 1; return e; }

        public static Label Text(string s, float size = 17, bool bold = false, Color? c = null, bool wrap = true)
        {
            var l = new Label(s) { enableRichText = false };
            if (bold) l.AddToClassList("f-bold");
            l.style.fontSize = size; l.style.color = c ?? Ink; l.style.whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap; l.style.unityTextAlign = TextAnchor.UpperLeft;
            if (!wrap) { l.style.overflow = Overflow.Hidden; l.style.textOverflow = TextOverflow.Ellipsis; }
            return l.Pad(0, 0).Gap();
        }
        public static Label Title(string s) => Text(s, 22, true).Gap(34, 0, 12);
        public static Label Caption(string s) => Text(s, 16, true).Gap(0, 0, 6);
        public static Label Hint(string s) => Text(s, 15, false, Soft);
        public static Label Error() { Label l = Text("", 15, true, Bad).Gap(6); l.Show(false); return l; }

        /// A button without the look the game gives its own.
        public static Button Tap(Action act, params VisualElement[] inside)
        {
            var b = new Button(act) { text = "" };
            b.style.flexDirection = FlexDirection.Row; b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center; b.style.minWidth = b.style.minHeight = 0; b.style.width = b.style.height = StyleKeyword.Auto;
            b.style.fontSize = 16; b.style.color = Ink;
            foreach (VisualElement e in inside) e.pickingMode = PickingMode.Ignore;
            return b.Back(None).Border(0, None).Round(8).Pad(0, 0).Gap().Put(inside);
        }
        internal static Button Hover(this Button b, Color rest, Color over)
        {
            b.Back(rest);
            b.RegisterCallback<PointerEnterEvent>(_ => b.Back(over)); b.RegisterCallback<PointerLeaveEvent>(_ => b.Back(rest));
            return b;
        }
        public static Button Small(string s, Action act, Color? c = null) => Tap(act, Text(s, 15, true, c, false)).Border(1.5f, Line).Pad(6, 13).Hover(White, Pink);
        public static Button Link(string s, Action act) => Tap(act, Text(s, 15, true, BerryDark, false)).Pad(5, 8).Hover(None, Pink);
        public static Button Primary(string s, Action act) => Tap(act, Text(s, 18, true, White, false)).Pad(12, 16).Hover(Berry, BerryDark);
        public static void Rename(this Button b, string s) => b.Q<Label>().text = s;

        /// One of several choices.
        public class Choice : Button
        {
            private readonly Label label; private readonly VisualElement icon; private bool on, over;
            public object Tag;
            public Choice(string s, Action act, Texture2D picture = null, bool tall = false) : base(act)
            {
                Tap2(this);
                if (picture != null)
                {
                    icon = new VisualElement { pickingMode = PickingMode.Ignore }.Size(30, 30);
                    icon.Picture(picture, true); Add(icon);
                    if (tall) style.flexDirection = FlexDirection.Column; else icon.style.marginRight = 8;
                }
                label = Text(s, 16, true, null, false); label.pickingMode = PickingMode.Ignore; if (tall) label.style.marginTop = 4;
                Add(label);
                RegisterCallback<PointerEnterEvent>(_ => { over = true; Draw(); }); RegisterCallback<PointerLeaveEvent>(_ => { over = false; Draw(); });
                Draw();
            }
            private static void Tap2(Button b)
            {
                b.text = ""; b.style.flexDirection = FlexDirection.Row; b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center; b.style.minWidth = b.style.minHeight = 0; b.style.width = b.style.height = StyleKeyword.Auto;
                b.Round(8).Pad(7, 14).Gap(0, 8, 8);
            }
            public bool On { get => on; set { on = value; Draw(); } }
            private void Draw()
            {
                this.Back(on ? Berry : over ? Pink : White).Border(1.5f, on ? Berry : Line);
                label.style.color = on ? White : Ink;
                if (icon != null) icon.style.unityBackgroundImageTintColor = on ? White : Berry;
            }
        }

        public static Button Check(string s, Action<bool> set, out Action<bool> show)
        {
            bool on = false;
            var box = new VisualElement().Size(24, 24).Round(5); box.style.flexShrink = 0; box.style.alignItems = Align.Center; box.style.justifyContent = Justify.Center;
            var mark = new HsIcon("check"); mark.style.width = mark.style.height = 18; mark.style.color = White; mark.pickingMode = PickingMode.Ignore; box.Add(mark);
            Label l = Text(s, 16).Gap(0, 0, 0, 10); l.style.flexShrink = 1;
            void Draw() { box.Back(on ? Berry : White).Border(1.5f, on ? Berry : Edge); mark.visible = on; }
            Button b = Tap(null, box, l); b.style.justifyContent = Justify.FlexStart; b.style.alignSelf = Align.FlexStart; b.Pad(3, 0);
            b.clicked += () => { on = !on; Draw(); set(on); };
            show = v => { on = v; Draw(); };
            Draw();
            return b;
        }

        public class Box : TextField
        {
            private readonly bool digits; private bool quiet;
            public Box(string hint, int max, Action<string> set, bool digits = false)
            {
                this.digits = digits; maxLength = max; isDelayed = false; label = "";
                Hint = hint;
                this.Gap().Pad(0, 0); style.width = StyleKeyword.Auto; style.fontSize = 17; style.minHeight = 40; style.flexShrink = 1; style.minWidth = 0;
                VisualElement i = this.Q(textInputUssName) ?? this;
                i.Back(White).Border(1.5f, Edge).Round(8).Pad(7, 11); i.style.color = Ink; i.style.fontSize = 17; i.style.unityTextAlign = TextAnchor.MiddleLeft; i.style.minWidth = 0;
                RegisterCallback<FocusInEvent>(_ => i.Border(1.5f, Berry)); RegisterCallback<FocusOutEvent>(_ => i.Border(1.5f, Edge));
                this.RegisterValueChangedCallback(e =>
                {
                    if (e.target != this || quiet) return;
                    string v = e.newValue ?? "";
                    if (digits && !v.All(char.IsDigit)) { v = new string(v.Where(char.IsDigit).ToArray()); SetValueWithoutNotify(v); }
                    set(v);
                });
            }
            public string Hint { set { textEdition.placeholder = value; textEdition.hidePlaceholderOnFocus = false; } }
            public string Value { get => value ?? ""; set { quiet = true; SetValueWithoutNotify(value ?? ""); quiet = false; } }
        }

        public static VisualElement Field(string name, VisualElement box) { VisualElement c = Col().Put(Caption(name), box); c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0; return c; }
        public static VisualElement Pair(VisualElement a, VisualElement b) { VisualElement r = Row(); r.style.alignItems = Align.FlexStart; if (b != null) a.style.marginRight = 16; return r.Put(a, b).Gap(14); }

        /// A slider whose value can also be left to the game.
        public class Auto : VisualElement
        {
            public Action Changed;
            private readonly HsSlider slider = new HsSlider(); private readonly Label text; private readonly Button reset; private readonly Func<double, string> words; private double min, max, step, start;
            public double? Value { get; private set; }
            public Auto(string name, double start, Func<double, string> words = null, double max = 100, double step = 5)
            {
                this.start = start; this.words = words; this.max = max; this.step = step;
                style.flexDirection = FlexDirection.Row; style.alignItems = Align.Center; this.Gap(0, 0, 8);
                Label l = Text(name, 16); l.style.width = 150; l.style.flexShrink = 0;
                slider.style.flexGrow = 1; slider.style.minWidth = 80; slider.style.maxWidth = 420;
                text = Text("", 16, true); text.style.width = 96; text.style.unityTextAlign = TextAnchor.MiddleRight; text.style.flexShrink = 0;
                reset = Link(words != null ? "Usual" : "Automatic", () => { Set(null); Changed(); }); reset.style.flexShrink = 0; reset.style.marginLeft = 6;
                this.Put(l, slider, text, reset);
                slider.Changed += v => { Value = Math.Round((min + v * (this.max - min)) / this.step) * this.step; Draw(); Changed(); };
                Set(null);
            }
            public void Range(double lo, double hi, double usual) { min = lo; max = hi; start = usual; Set(Value); }
            public void Set(double? v) { Value = v; slider.Value = (float)(((v ?? start) - min) / (max - min)); Draw(); }
            private void Draw()
            {
                text.text = words != null ? words(Value ?? start) : Value == null ? "Automatic" : Math.Round(Value.Value) + "%";
                text.style.color = Value == null ? Soft : Ink;
                slider.style.opacity = Value == null ? .55f : 1;
                reset.visible = Value != null;
            }
        }

        /// Two signs the game has no icon for.
        public static VisualElement Sign(string what, Color? c = null)
        {
            float[][] lines = what == "bin" ? new[] { new float[] { 3, 5, 15, 5 }, new float[] { 7, 5, 7, 3, 11, 3, 11, 5 }, new float[] { 4.5f, 5, 5.3f, 15.5f, 12.7f, 15.5f, 13.5f, 5 }, new float[] { 7.6f, 8, 7.6f, 12.5f }, new float[] { 10.4f, 8, 10.4f, 12.5f } }
                : new[] { new float[] { 3, 15, 4, 11.4f, 12, 3.4f, 14.6f, 6, 6.6f, 14, 3, 15 }, new float[] { 10, 5.4f, 12.6f, 8 } };
            var e = new VisualElement { pickingMode = PickingMode.Ignore }.Size(18, 18);
            e.generateVisualContent += m =>
            {
                Painter2D d = m.painter2D; d.strokeColor = c ?? Ink; d.lineWidth = 1.7f; d.lineCap = LineCap.Round; d.lineJoin = LineJoin.Round;
                foreach (float[] l in lines) { d.BeginPath(); d.MoveTo(new Vector2(l[0], l[1])); for (int i = 2; i < l.Length; i += 2) d.LineTo(new Vector2(l[i], l[i + 1])); d.Stroke(); }
            };
            return e;
        }

        public static ScrollView Scroll()
        {
            var s = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            s.AddToClassList("dp-scroll"); s.style.flexGrow = 1; s.style.flexShrink = 1; s.style.height = StyleKeyword.Auto; s.style.width = StyleKeyword.Auto; s.Gap();
            return s;
        }
    }

    /// Windows' own window for choosing files.
    internal static class Dialogs
    {
        public const string Pictures = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff", Models = ItemMaker.Shape3D.Filter;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Open
        {
            public int size; public IntPtr owner, instance; public string filter, customFilter; public int maxCustom, index; public IntPtr file; public int maxFile; public string fileTitle; public int maxTitle; public string folder, title;
            public int flags; public short offset, extension; public string defaultExtension; public IntPtr custData, hook; public string template; public IntPtr reserved; public int reserved2, flagsEx;
        }
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)] private static extern bool GetOpenFileNameW(ref Open o);
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)] private static extern bool GetSaveFileNameW(ref Open o);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string kind, string name);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint which);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr GetLastActivePopup(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("ole32.dll")] private static extern int OleInitialize(IntPtr zero);
        [DllImport("ole32.dll")] private static extern void OleUninitialize();

        private static IntPtr GameWindow()
        {
            for (IntPtr w = IntPtr.Zero; (w = FindWindowExW(IntPtr.Zero, w, "UnityWndClass", null)) != IntPtr.Zero; ) { GetWindowThreadProcessId(w, out uint p); if (p == GetCurrentProcessId()) return w; }
            return IntPtr.Zero;
        }

        // The window has a thread of its own. If the game waited for it, the game could not answer Windows when the player goes to the
        // desktop and back, and no click would reach it again.
        private static volatile bool open, closed;
        private static IntPtr game; private static object answer; private static Action<object> next; private static float led;

        private static void Ask(Func<IntPtr, object> window, Action<object> then)
        {
            if (open) { Front(); return; }
            open = true; closed = false; answer = null; next = then; game = GameWindow(); led = Time.realtimeSinceStartup;
            if (game != IntPtr.Zero) hook = SetWindowsHookExW(5, asked, IntPtr.Zero, GetWindowThreadProcessId(game, out _));
            var t = new System.Threading.Thread(() =>
            {
                int ole = OleInitialize(IntPtr.Zero);
                try { answer = window(game); } catch (Exception e) { Plugin.Log.LogWarning("The file window: " + e.Message); }
                finally { if (ole >= 0) OleUninitialize(); closed = true; }
            }) { IsBackground = true, Name = "CustomItems files" };
            t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start();
        }

        /// The file window, once it is there, or a question it asks.
        private static IntPtr Window()
        {
            for (IntPtr w = IntPtr.Zero; (w = FindWindowExW(IntPtr.Zero, w, "#32770", null)) != IntPtr.Zero; ) if (Ours(w) && IsWindowVisible(w) && GetWindow(w, 4) == game) return GetLastActivePopup(w);
            return IntPtr.Zero;
        }
        private static bool Ours(IntPtr w) { GetWindowThreadProcessId(w, out uint p); return p == GetCurrentProcessId(); }
        private static void Front() { IntPtr w = Window(); if (w == IntPtr.Zero) return; SetForegroundWindow(w); led = Time.realtimeSinceStartup; }

        /// The game takes no clicks while the file window is open, so coming back to the game leads to that window.
        private static void Mind() { if (GetForegroundWindow() == game && Time.realtimeSinceStartup - led > .1f) Front(); }

        // A full-screen game minimises itself as soon as another window is used, its own file window too, and takes that along. Windows asks
        // first, and is told no when the other window is the game's own. When the player goes somewhere else it still happens.
        private delegate IntPtr Hook(int code, IntPtr window, IntPtr how);
        [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookExW(int kind, Hook hook, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr window, IntPtr how);
        private static readonly Hook asked = Asked; private static IntPtr hook;
        private static IntPtr Asked(int code, IntPtr window, IntPtr how)
        {
            if (code == 1 && window == game && ((int)how.ToInt64() & 0xFFFF) is int h && (h == 2 || h == 6 || h == 7 || h == 11))   // the ways to minimise
            {
                IntPtr front = GetForegroundWindow();
                if (front == IntPtr.Zero || Ours(front)) return new IntPtr(1);
            }
            return CallNextHookEx(hook, code, window, how);
        }

        /// Every frame: hands over what was chosen. Until then the file window stays in front of the game.
        private static readonly System.Collections.Concurrent.ConcurrentQueue<Action> posts = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        /// From any thread: to be done in one of the next frames.
        public static void Post(Action a) => posts.Enqueue(a);

        public static void Tick()
        {
            for (int i = 0; i < 6 && posts.TryDequeue(out Action a); i++) try { a(); } catch (Exception e) { Plugin.Log.LogError(e); }
            if (!open) return;
            if (!closed) { Mind(); return; }
            if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
            if (game != IntPtr.Zero) { if (IsIconic(game)) ShowWindow(game, 9); SetForegroundWindow(game); }
            open = false; Action<object> then = next; object got = answer; next = null; answer = null;
            if (got != null) try { then(got); } catch (Exception e) { Plugin.Log.LogError(e); }
        }

        /// A folder. Nothing happens when it was cancelled, here and below.
        public static void Folder(string title, Action<string> then) => Ask(owner => ItemMaker.FolderDialog.Show(owner, title), o => then((string)o));

        /// Where to save a file. Windows asks before it replaces one.
        public static void Save(string title, string filter, string name, Action<string> then) => Ask(owner =>
        {
            const int room = 4000;
            IntPtr file = Marshal.AllocHGlobal(room * 2);
            try
            {
                Marshal.Copy(new byte[room * 2], 0, file, room * 2); Marshal.Copy(name.ToCharArray(), 0, file, Math.Min(name.Length, room - 1));
                var o = new Open { owner = owner, filter = filter.Replace('|', '\0') + "\0\0", index = 1, file = file, maxFile = room, title = title, flags = 0x80000 | 0x800 | 0x8 | 0x4 | 0x2, defaultExtension = "zip" };
                o.size = Marshal.SizeOf(typeof(Open));
                return GetSaveFileNameW(ref o) ? Names(file, room, false).FirstOrDefault() : null;
            }
            finally { Marshal.FreeHGlobal(file); }
        }, o => then((string)o));

        /// The chosen files, at least one.
        public static void Choose(string title, string filter, bool many, Action<string[]> then) => Ask(owner =>
        {
            const int room = 32000;
            IntPtr names = Marshal.AllocHGlobal(room * 2);
            try
            {
                Marshal.Copy(new byte[room * 2], 0, names, room * 2);
                var o = new Open { owner = owner, filter = filter.Replace('|', '\0') + "\0\0", index = 1, file = names, maxFile = room, title = title, flags = 0x80000 | 0x1000 | 0x800 | 0x8 | 0x4 | (many ? 0x200 : 0) };
                o.size = Marshal.SizeOf(typeof(Open));
                if (!GetOpenFileNameW(ref o)) return null;
                string[] all = Names(names, room, many); return all.Length > 0 ? all : null;
            }
            finally { Marshal.FreeHGlobal(names); }
        }, o => then((string[])o));

        /// One file: its path. Several: the folder and then each name, all separated by zeros.
        /// When only one may be chosen nothing after its zero counts: older text can still be there.
        internal static string[] Names(IntPtr names, int room, bool many)
        {
            var parts = new List<string>();
            for (int at = 0; at < room; ) { string s = Marshal.PtrToStringUni(names + at * 2); if (string.IsNullOrEmpty(s)) break; parts.Add(s); at += s.Length + 1; if (!many) break; }
            return parts.Count < 2 ? parts.ToArray() : parts.Skip(1).Select(n => System.IO.Path.Combine(parts[0], n)).ToArray();
        }
    }
}
