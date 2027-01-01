// dotnet run [-- MimesisMenuLib.dll managedDir melonLoaderDir]  The second form also checks the built library against the game.
using MimesisMenuLib;
using MimesisUi;
using Mono.Cecil;

int failed = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "pass  " : "FAIL  ") + name); if (!ok) failed++; }

if (args.Length == 3)
{
    var resolver = new DefaultAssemblyResolver();
    foreach (string d in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(d);
    resolver.AddSearchDirectory(args[1]);
    resolver.AddSearchDirectory(args[2]);
    foreach (string dll in args[0].Split(','))
    {
    var module = ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = resolver });
    var missing = new List<string>();
    int count = 0;
    foreach (var t in module.GetTypeReferences())
    {
        count++;
        try { if (t.Resolve() == null) missing.Add(t.FullName); } catch (Exception e) { missing.Add($"{t.FullName}: {e.Message}"); }
    }
    foreach (var m in module.GetMemberReferences())
    {
        count++;
        try { if (m.Resolve() == null) missing.Add(m.FullName); } catch (Exception e) { missing.Add($"{m.FullName}: {e.Message}"); }
    }
    missing.ForEach(m => Console.WriteLine("      missing " + m));
    Check($"{module.Name}: all {count} references exist in the real game files", missing.Count == 0);
    var asm = module.Assembly;
    if (module.Name == "MimesisMenuLib.dll")
    {
        // MimesisCustomisation, and maybe other mods, call this by name.
        var menu = module.GetType("MimesisMenuLib.ModMenu");
        Check("other mods can reach SetMenu", menu.IsPublic && menu.Methods.Count(m => m.Name == "SetMenu") == 1 && menu.Methods.Single(m => m.Name == "SetMenu") is { IsPublic: true, IsStatic: true } set
            && set.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(new[] { "MelonLoader.MelonBase", "System.Action", "System.Boolean" }));
        Check("the library shows only its interface", module.Types.Where(t => t.IsPublic).Select(t => t.Name).OrderBy(n => n).SequenceEqual(new[] { "LibMain", "ModMenu" }));
    }
    Check("may use non-public game members", asm.CustomAttributes.Any(a => a.AttributeType.Name == "IgnoresAccessChecksToAttribute"));
    Console.WriteLine("      depends on: " + string.Join(", ", module.AssemblyReferences.Select(a => a.Name)));
    }
}

// Click through the Mods list the way a player does.
{
    var canvas = new FakeCanvas();
    void Dump(string name) { if (Environment.GetEnvironmentVariable("PANEL_SVG") is string dir) File.WriteAllText(Path.Combine(dir, name + ".svg"), canvas.Svg()); }
    var mods = new ModsPanel();
    bool toggle = false; string choice = "B", number = "5", words = "hello"; int opened = 0, own = 0, cleared = 0;
    var settings = new List<ModSetting>
    {
        new() { Kind = SettingKind.Heading, Name = "General" },
        new() { Kind = SettingKind.Switch, Name = "Enabled", Description = "Turns the mod on. " + new string('x', 200), Get = () => toggle ? "true" : "false", Set = v => { toggle = v == "true"; return true; }, Reset = () => toggle = false },
        new() { Kind = SettingKind.Choice, Name = "Mode", Choices = new[] { "A", "B", "C" }, Get = () => choice, Set = v => { choice = v; return true; } },
        new() { Kind = SettingKind.Number, Name = "Amount", Min = 0, Max = 10, Whole = true, Get = () => number, Set = v => { if (!int.TryParse(v, out _)) return false; number = v; return true; } },
        new() { Kind = SettingKind.Text, Name = "Words", Get = () => words, Set = v => { words = v; return true; } },
        new() { Kind = SettingKind.Button, Name = "Cache", Get = () => "Clear it", Set = v => { cleared++; return true; } },
    };
    var list = Enumerable.Range(1, 14).Select(i => new ModItem { Name = "Mod " + i, Version = "1." + i, Author = "Someone" }).ToList();
    list[1].Settings = () => settings; list[1].OpenMenu = () => opened++; list[1].MenuLabel = "Open its menu (F9)";
    list[2].OpenMenu = () => own++; list[2].MenuOnly = true;
    bool ModsFrame(float mx = 0, float my = 0, bool pressed = false, float scroll = 0, bool held = false, string? typed = null, bool enter = false)
    { canvas.Clear(); return mods.Draw(canvas, new PanelInput { X = mx, Y = my, Pressed = pressed, Held = pressed || held, Scroll = scroll, Typed = typed, Enter = enter, ScreenWidth = 1920, ScreenHeight = 1080 }, list); }
    bool ModsClick(string label) { ModsFrame(); var b = canvas.Find(label); bool stay = ModsFrame(b.X + b.W / 2, b.Y + b.H / 2, true); return stay && ModsFrame(); }
    mods.Open();
    Check("mods list opens", ModsFrame() && canvas.Has("Mod 1") && canvas.Has("Mods (14)")); Dump("mods");
    for (int i = 0; i < 20; i++) ModsFrame(900, 500, scroll: -1);
    Check("the wheel reaches the last mod", canvas.Has("Mod 14"));
    for (int i = 0; i < 20; i++) ModsFrame(900, 500, scroll: 1);
    ModsClick("Mod 3"); Check("a mod with only a menu opens it at once", own == 1 && canvas.Has("Mods (14)"));
    ModsClick("Mod 1"); Check("a mod without settings says so", canvas.Has("This mod has no settings that can be changed here.")); ModsClick("All mods");
    ModsClick("Mod 2"); Check("clicking a mod shows its settings", canvas.Has("Enabled") && canvas.Has("Words")); Dump("settings");
    ModsClick("Off"); Check("a switch can be flipped", toggle && canvas.Has("On"));
    ModsClick("Default"); Check("and put back", !toggle);
    ModsClick("Clear it"); Check("a mod's own button works", cleared == 1);
    var modeRow = canvas.Find("Mode"); ModsClick(">"); Check("a choice moves on", choice == "C"); ModsClick(">"); Check("and around", choice == "A");
    var amount = canvas.Find("Amount"); ModsFrame(amount.X + 392 + 70, amount.Y + 24, true); ModsFrame(3000, 10, held: true); ModsFrame();
    Check("a number slides to its end", number == "10");
    var field = canvas.Find("Words"); ModsFrame(field.X + 420, field.Y + 24, true); ModsFrame(typed: "!"); Check("half-typed text does not count yet", words == "hello"); Dump("typing");
    ModsFrame(enter: true); Check("Enter takes it", words == "hello!");
    field = canvas.Find("Amount"); ModsFrame(field.X + 392 + 200, field.Y + 24, true); ModsFrame(typed: "abc"); ModsFrame(5, 5, true); ModsFrame();
    Check("nonsense in a number is refused", number == "10" && canvas.Has("10"));
    ModsClick("Open its menu (F9)"); Check("its own menu can be opened", opened == 1);
    ModsClick("All mods"); Check("back to the list", canvas.Has("Mods (14)")); Check("back closes the mods list", !ModsClick("Back"));
    Check("key names are understood", HotKeys.VirtualKey("F9") == 0x78 && HotKeys.VirtualKey("Insert") == 0x2D && HotKeys.VirtualKey("Alpha1") == '1' && HotKeys.VirtualKey("Digit1") == '1' && HotKeys.VirtualKey("k") == 'K' && HotKeys.VirtualKey("None") == 0 && HotKeys.VirtualKey("Mouse0") == 0 && HotKeys.VirtualKey("true") == 0);
    Check("menu keys are told from others", HotKeys.OpensMenu("ToggleKey") && HotKeys.OpensMenu("PanelKey") && HotKeys.OpensMenu("ToggleMenu") && HotKeys.OpensMenu("_panelKey") && !HotKeys.OpensMenu("BackpackKey"));
}
Console.WriteLine(failed == 0 ? "ALL PASSED" : $"{failed} FAILED");
return failed;

class FakeCanvas : ICanvas
{
    public readonly List<(Box box, int rgb)> Fills = new();
    private readonly List<(Box box, string text)> _texts = new();
    private readonly System.Text.StringBuilder _svg = new();
    private int _clips;
    public void Clear() { Fills.Clear(); _texts.Clear(); _svg.Clear(); }
    public bool Has(string text) => _texts.Any(t => t.text == text);
    public Box Find(string text) => _texts.First(t => t.text == text).box;
    public string Svg() => FormattableString.Invariant($"<svg xmlns='http://www.w3.org/2000/svg' width='1300' height='950' style='background:#667'>{_svg}</svg>");
    private void Add(FormattableString s) => _svg.AppendLine(FormattableString.Invariant(s));
    public void Fill(Box b, int rgb, float alpha) { Fills.Add((b, rgb)); Add($"<rect x='{b.X}' y='{b.Y}' width='{b.W}' height='{b.H}' fill='#{rgb:X6}' opacity='{alpha}'/>"); }
    public void Text(Box b, string text, int size, int rgb, bool center)
    {
        _texts.Add((b, text));
        Add($"<foreignObject x='{b.X}' y='{b.Y}' width='{b.W}' height='{b.H}'><div xmlns='http://www.w3.org/1999/xhtml' style='font:{size}px Arial;line-height:1.1;color:#{rgb:X6};height:100%;display:flex;align-items:center;justify-content:{(center ? "center" : "flex-start")};text-align:{(center ? "center" : "left")};overflow:hidden;white-space:{(size < 10 ? "normal" : "pre")}'>{System.Net.WebUtility.HtmlEncode(text)}</div></foreignObject>");
    }
    public void Picture(Box b, string sheet, int index, int count, int tint)
    {
        int rows = (count + 7) / 8;
        Add($"<svg x='{b.X}' y='{b.Y}' width='{b.W}' height='{b.H}' viewBox='{index % 8} {index / 8} 1 1'><image href='{sheet}' width='8' height='{rows}' preserveAspectRatio='none'/></svg>");
    }
    public void Preview(Box b, bool drawable) { }
    public void BeginClip(Box b) => Add($"<clipPath id='c{++_clips}'><rect x='{b.X}' y='{b.Y}' width='{b.W}' height='{b.H}'/></clipPath><g clip-path='url(#c{_clips})'>");
    public void EndClip() => _svg.AppendLine("</g>");
}
