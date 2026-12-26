using System.Text.Json.Nodes;
using Apix.Core;

int passed=0;
void Check(bool condition,string name) { if(!condition) throw new Exception("FAIL: "+name); passed++; }
void Reject(Action a,string name) { try { a(); throw new Exception("Expected rejection: "+name); } catch(ImportException) { passed++; } }
var fixtureDir=new DirectoryInfo(AppContext.BaseDirectory);
while(fixtureDir is not null && !File.Exists(Path.Combine(fixtureDir.FullName,"sanitized-export.txt"))) fixtureDir=fixtureDir.Parent!;
if(fixtureDir is null) throw new FileNotFoundException("sanitized-export.txt не найден выше "+AppContext.BaseDirectory);
string fixturePath=Path.Combine(fixtureDir.FullName,"sanitized-export.txt");
string text=File.ReadAllText(fixturePath);
var result=ExportImporter.Import(text);
var profile=result.Profile;
Check(profile.Triggers.Count==21 && profile.Macros.Count==5,"fixture counts");
Check(profile.Triggers.All(t=>!t.Enabled),"default disabled");
Check(profile.Triggers.Single(t=>t.SpellId==17364).Key=="3","stormstrike key");
Check(profile.Triggers.Single(t=>t.SpellId==187874).Keys.SequenceEqual(["BUTTON5","5"]),"two bindings");
Check(profile.Identity?.Color==new Rgb(107,250,195),"identity");
Check(Palette.FindConflicts(profile.Triggers.Select(t=>(t.Name,t.Color)),10).Count==0,"palette 10");
Check(Palette.FindConflicts(profile.Triggers.Select(t=>(t.Name,t.Color)),16).Count>0,"palette 16");
Check(!Rgb.TryParse("# 0FF00",out _),"reject whitespace in hex");
Check(KeyChord.TryParse("SHIFT-R",out var shift) && shift is {Shift:true,Key:"R"},"modifier");
Check(KeyChord.TryParse("BUTTON5",out var mouse) && mouse?.Kind==KeyKind.Mouse,"mouse parsed, not dispatched");
Check(!KeyChord.TryParse("CTRL-CTRL-F",out _),"duplicate modifier");
Check(!KeyChord.TryParse("WHEEL-SOMETHING",out _),"unknown key");
Check(ColorMatcher.Match(profile,null,10).State==MatchState.CaptureError,"error differs from black");
Check(ColorMatcher.Match(profile,Rgb.Black,10).State==MatchState.Black,"black");
Check(ColorMatcher.Match(profile,new(255,255,255),10).State==MatchState.Unknown,"unknown");
var target=profile.Triggers.Single(t=>t.SpellId==17364);
Check(ColorMatcher.Match(profile,target.Color,10).State==MatchState.Disabled,"disabled match");
var enabled=profile with {Triggers=profile.Triggers.Select(t=>t.SpellId==17364?t with {Enabled=true}:t).ToList()};
Check(ColorMatcher.Match(enabled,target.Color,10).State==MatchState.Matched,"enabled match");
Check(ColorMatcher.Match(enabled,new(16,1,255),16).State==MatchState.Ambiguous,"ambiguous even when disabled");
Check(IdentityMatcher.Match([profile],profile.Identity!.Color,10)==profile,"identity match");
Check(IdentityMatcher.Match([profile,profile],profile.Identity.Color,10) is null,"identity ambiguity");
var nearTwin=profile with {Identity=profile.Identity! with {Color=new Rgb(107,250,185)}};
Check(IdentityMatcher.Match([nearTwin,profile],profile.Identity!.Color,10)==profile,"closest identity wins over a near twin");
Check(IdentityMatcher.Match([nearTwin,profile],new Rgb(107,250,190),10) is null,"exact identity tie stays ambiguous");
Reject(()=>ExportImporter.Import("APIX_EXPORT:{\"schemaVersion\":2,\"schemaVersion\":2}"),"duplicate json field");
Reject(()=>ExportImporter.Import(text.Replace("\"schemaVersion\":2","\"schemaVersion\":3")),"wrong schema");
Reject(()=>ExportImporter.Import(text.Replace("#00FF93","#000000")),"black trigger");
Reject(()=>ExportImporter.Import(text.Replace("#00FF93","#00FFB4")),"identical colors");
Reject(()=>ExportImporter.Import(text.Replace("#00FF93","#00FFA4")),"overlap ±10");
Reject(()=>ExportImporter.Import(text+" nonsense"),"trailing junk");
Reject(()=>ExportImporter.Import(new string('x',2_000_001)),"oversized");
var root=JsonNode.Parse(text[12..])!.AsObject();
root["triggers"]![0]!["key"]="CUSTOM_X"; root["triggers"]![0]!["keys"]=new JsonArray("CUSTOM_X");
var unsupported=ExportImporter.Import(root.ToJsonString());
Check(unsupported.Warnings.Any(s=>s.Contains("CUSTOM_X")),"unsupported key warning");
// A chord may parse (and be usable as a global hotkey) yet have no SendInput plan.
// The importer must warn about that too, matching Native.CanSend in the UI.
Check(KeyChord.TryParse("MINUS",out _) && InputPlanner.Create("MINUS") is null,"OEM key parses but is not dispatchable");
var oemRoot=JsonNode.Parse(text[12..])!.AsObject();
oemRoot["triggers"]![0]!["key"]="MINUS"; oemRoot["triggers"]![0]!["keys"]=new JsonArray("MINUS");
Check(ExportImporter.Import(oemRoot.ToJsonString()).Warnings.Any(s=>s.Contains("MINUS")),"non-dispatchable key warns on import");
root["identity"]=null; var noIdentity=ExportImporter.Import(root.ToJsonString());
Check(noIdentity.Profile.Identity is null && noIdentity.Warnings.Any(s=>s.Contains("Identity")),"missing identity warning");
var warnRoot=JsonNode.Parse(text[12..])!.AsObject();
warnRoot["identity"]!["color"]="#00FFA3";
Check(ExportImporter.Import("APIX_EXPORT:"+warnRoot.ToJsonString()).Warnings.Any(s=>s.Contains("identity")),"identity colour near a trigger colour warns");
warnRoot["identityWarning"]="проверка предупреждения";
Check(ExportImporter.Import("APIX_EXPORT:"+warnRoot.ToJsonString()).Warnings.Any(s=>s.Contains("Аддон: проверка предупреждения")),"addon identity warning surfaces on import");
// Exact-match safety for multi-pixel samples.
var same=Enumerable.Repeat<Rgb?>(target.Color,9).ToArray();
Check(ColorMatcher.MatchArea(enabled,same,10).State==MatchState.Matched,"3x3 stable match");
Check(ColorMatcher.MatchArea(enabled,Enumerable.Repeat<Rgb?>(Rgb.Black,9).ToArray(),10).State==MatchState.Black,"black chat guard signal never matches a trigger");
var mixed=same.ToArray(); mixed[4]=Rgb.Black;
Check(ColorMatcher.MatchArea(enabled,mixed,10).State==MatchState.MixedArea,"3x3 mixed match and black fails closed");
Check(ColorMatcher.IsBlackTransition(ColorMatcher.MatchArea(enabled,mixed,10),mixed,10),"black transition waits without firing");
var mixedOther=same.ToArray(); mixedOther[4]=new Rgb(255,255,255);
Check(!ColorMatcher.IsBlackTransition(ColorMatcher.MatchArea(enabled,mixedOther,10),mixedOther,10),"non-black mixed area is not treated as chat transition");
mixed[4]=null; Check(ColorMatcher.MatchArea(enabled,mixed,10).State==MatchState.CaptureError,"3x3 read failure");
Check(ColorMatcher.MatchArea(enabled,Array.Empty<Rgb?>(),10).State==MatchState.CaptureError,"empty area");
Check(ColorMatcher.MatchArea(enabled,[new Rgb(16,1,255)],16).State==MatchState.Ambiguous,"area ambiguity");
// A player's held modifiers never cause a stop; when a target chord needs one,
// the plan reuses it without sending a synthetic release for that modifier.
var heldShift=new HashSet<ushort>{0x10};
var reusable=InputPlanner.Create("SHIFT-F",heldShift)!;
Check(reusable.Steps.Count==2 && reusable.Steps.All(x=>x.VirtualKey==0x46),"held target modifier is not synthetically pressed or released");
var prefixWithHeld=InputPlanner.ReleasesForPrefix(reusable,1);
Check(prefixWithHeld.Count==1 && prefixWithHeld[0].VirtualKey==0x46 && prefixWithHeld[0].Up,"partial release excludes player's modifier");
var mixedMods=InputPlanner.Create("CTRL-SHIFT-R",heldShift)!;
Check(mixedMods.Steps.Count==4 && mixedMods.Steps[0].VirtualKey==0x11 && mixedMods.Steps[^1].VirtualKey==0x11 && mixedMods.Steps.All(x=>x.VirtualKey!=0x10),"only missing target modifiers synthesized");
var unrelated=InputPlanner.Create("F",heldShift)!;
Check(unrelated.Steps.Count==2 && unrelated.Steps.All(x=>x.VirtualKey==0x46),"unrelated held modifier does not suppress send");
var heldMouseChord=InputPlanner.Create("SHIFT-BUTTON4",heldShift)!;
Check(heldMouseChord.IsMouse && heldMouseChord.Steps.Count==2 && heldMouseChord.Steps.All(x=>x.Device==InputDevice.Mouse),"held modifier reused for mouse chord");
var m4=InputPlanner.Create("SHIFT-BUTTON4")!;
Check(m4.IsMouse && m4.MainVirtualKey==5 && m4.Steps.Count==4,"mouse four plan");
Check(m4.Steps[1] is {Device:InputDevice.Mouse,MouseFlag:0x80,MouseData:1,Up:false} && m4.Steps[2] is {MouseFlag:0x100,MouseData:1,Up:true},"XBUTTON1 packet");
var m5=InputPlanner.Create("CTRL-BUTTON5")!;
Check(m5.IsMouse && m5.MainVirtualKey==6 && m5.Steps[1].MouseData==2,"XBUTTON2 packet");
Check(InputPlanner.ReleasesForPrefix(m4,0).Count==0,"zero accepted: no releases");
var release=InputPlanner.ReleasesForPrefix(m4,2);
Check(release.Count==2 && release[0] is {Device:InputDevice.Mouse,MouseFlag:0x100,MouseData:1,Up:true} && release[1] is {Device:InputDevice.Keyboard,VirtualKey:0x10,Up:true},"partial mouse releases in reverse");
Check(InputPlanner.ReleasesForPrefix(m4,4).Count==0,"complete sequence leaves no held keys");
var arrow=InputPlanner.Create("LEFT")!;
Check(arrow.Steps.All(s=>s.Extended),"extended navigation key");
Check(InputPlanner.Create("NUMPADENTER")!.Steps.All(s=>s.Extended),"numpad enter extended");
Check(InputPlanner.Create("WHEEL-SOMETHING") is null && InputPlanner.Create("MINUS") is null,"unsupported input rejected");
// Synthetic client captures: location and scale come from the exported UI layout.
PixelFrame Picture(int width,int height, params (int X,int Y,int Size,Rgb Color)[] boxes)
{
    byte[] b=new byte[width*height*4];
    for(int i=0;i<b.Length;i+=4) {b[i]=70;b[i+1]=70;b[i+2]=70;b[i+3]=255;}
    foreach(var box in boxes) for(int y=box.Y;y<box.Y+box.Size;y++) for(int x=box.X;x<box.X+box.Size;x++)
    { int n=(y*width+x)*4; b[n]=box.Color.B; b[n+1]=box.Color.G; b[n+2]=box.Color.R; }
    return new PixelFrame(width,height,b);
}
var photo=Picture(180,100,(30,12,20,target.Color),(53,12,20,profile.Identity!.Color));
var locate=PixelLocator.Find(photo,enabled,10,3);
Check(locate.State==LocateState.Found && locate.Location is {SpellX:40,SpellY:22,IdentityX:63,IdentityY:22},"locate moved blocks");
var scaled=Picture(240,160,(44,24,40,target.Color),(90,24,40,profile.Identity.Color));
var scaledResult=PixelLocator.Find(scaled,enabled,10,5);
Check(scaledResult.State==LocateState.Found && scaledResult.Location is {SpellX:64,SpellY:44,IdentityX:110,IdentityY:44},"locate 2x UI scale");
var fractional=Picture(240,130,(102,23,25,target.Color),(131,23,25,profile.Identity.Color));
var fractionalResult=PixelLocator.Find(fractional,enabled,10,3);
Check(fractionalResult.State==LocateState.Found && fractionalResult.Location is {SpellX:114,SpellY:35,IdentityX:143,IdentityY:35},"locate fractional 1.25 scale");
var ambiguous=Picture(300,120,(30,12,20,target.Color),(53,12,20,profile.Identity.Color),(180,12,20,target.Color),(203,12,20,profile.Identity.Color));
Check(PixelLocator.Find(ambiguous,enabled,10,1).State==LocateState.Ambiguous,"locator refuses two pairs");
var unknown=Picture(180,100,(30,12,20,new Rgb(80,80,80)),(53,12,20,profile.Identity.Color));
Check(PixelLocator.Find(unknown,enabled,10,3).State==LocateState.NotFound,"locator refuses unknown recommendation");
var black=Picture(180,100,(30,12,20,Rgb.Black),(53,12,20,profile.Identity.Color));
Check(PixelLocator.Find(black,enabled,10,3).State==LocateState.Found,"locator accepts reserved black");
Check(PixelLocator.Find(photo,noIdentity.Profile,10,3).State==LocateState.Invalid,"locator requires identity");
Check(WindowDiscoveryRules.LooksLikeWow("Wow-64","some window"),"classic Wow process");
Check(WindowDiscoveryRules.LooksLikeWow("WoWB","some window"),"custom WoW process");
Check(WindowDiscoveryRules.LooksLikeWow("CustomLauncher","World of Warcraft"),"game title fallback");
Check(WindowDiscoveryRules.LooksLikeWow("<недоступно>","WORLD OF WARCRAFT — TEST"),"game title case and process inaccessible");
Check(!WindowDiscoveryRules.LooksLikeWow("notepad","Notes"),"non-game requires manual choice");
Check(!WindowDiscoveryRules.LooksLikeWow(null,null),"empty window not detected");
Check(CompatibilityProbe.ReadLegacyProfile(),"v1 settings defaults for new fields");
// Focus loss/minimize pauses an armed session; a closed/replaced window stops.
Check(FocusPolicy.Decide(true,true,true)==FocusAction.Proceed,"foreground allows check");
Check(FocusPolicy.Decide(true,true,false)==FocusAction.Wait,"focus loss waits rather than stops");
Check(FocusPolicy.Decide(true,false,false)==FocusAction.Wait,"minimized window waits");
Check(FocusPolicy.Decide(true,true,true)==FocusAction.Proceed,"focus regained resumes checking");
Check(FocusPolicy.Decide(false,false,false)==FocusAction.Stop,"closed/replaced window stops");
Check(HotkeySpec.TryParse("Ctrl + Shift + F9",out var hotkey) && hotkey is {Text:"CTRL-SHIFT-F9",Modifiers:6,VirtualKey:0x78},"normalize global hotkey");
Check(hotkey!.ConflictsWithTrigger("ALT-F9") && !hotkey.ConflictsWithTrigger("F10"),"conflicting trigger base key is blocked");
Check(HotkeySpec.TryParse("F8",out var simpleHotkey) && simpleHotkey is {Modifiers:0,VirtualKey:0x77},"single key hotkey");
foreach(string alias in new[]{"~","`","Ё","ё","GRAVE","TILDE"}) {
    Check(HotkeySpec.TryParse(alias,out var grave) && grave is {Text:"~",Modifiers:0,VirtualKey:0xC0},"grave hotkey alias "+alias);
    Check(grave!.ConflictsWithTrigger("SHIFT-GRAVE"),"grave trigger collision "+alias);
}
Check(HotkeySpec.TryParse("CTRL-MINUS",out var minusHotkey) && minusHotkey is {Modifiers:2,VirtualKey:0xBD} && minusHotkey.ConflictsWithTrigger("SHIFT-MINUS"),"OEM key hotkey and conflict");
Check(HotkeySpec.TryParse("SEMICOLON",out var semicolonHotkey) && semicolonHotkey is {VirtualKey:0xBA},"OEM named hotkey");
Check(HotkeySpec.TryParse("CTRL+~",out var ctrlGrave) && ctrlGrave is {Text:"CTRL-~",Modifiers:2,VirtualKey:0xC0},"grave with ctrl");
Check(HotkeySpec.TryParse("SHIFT-~",out var shiftGrave) && shiftGrave is {Text:"SHIFT-~",Modifiers:4,VirtualKey:0xC0},"shift grave explicitly");
Check(HotkeySpec.TryParse("CTRL-~",out var reloadedGrave) && reloadedGrave==ctrlGrave,"grave saved hotkey round-trip");
Check(!HotkeySpec.TryParse("CTRL-F12",out _) && !HotkeySpec.TryParse("F12",out _),"emergency key reserved");
Check(!HotkeySpec.TryParse("BUTTON4",out _) && !HotkeySpec.TryParse("CTRL-CTRL-F9",out _) && !HotkeySpec.TryParse("",out _),"reject invalid global hotkeys");
// Clicker cadence: a single global interval, no GCD or per-spell anti-repeat.
var fast=new ClickSchedule(5);
Check(fast.Due(100),"5ms first click immediate"); fast.MarkSent(100);
Check(!fast.Due(104) && fast.Due(105),"5ms interval boundary"); fast.MarkSent(105);
Check(fast.Due(200),"5ms late click permitted"); fast.MarkSent(200);
Check(!fast.Due(200) && !fast.Due(204),"5ms skips catch-up");
try { _=new ClickSchedule(4); throw new Exception("expected invalid interval"); } catch(ArgumentOutOfRangeException) {passed++;}
var cadence=new ClickSchedule(15);
Check(cadence.Due(100),"first click immediate"); cadence.MarkSent(100);
Check(!cadence.Due(114) && cadence.Due(115),"15ms exact boundary"); cadence.MarkSent(115);
Check(cadence.Due(1000),"late tick may click once"); cadence.MarkSent(1000);
Check(!cadence.Due(1000) && !cadence.Due(1014),"late tick has no catch-up burst");
Check(!cadence.Due(999),"monotonic clock must not move backwards");
var sampleRows=profile.Triggers.Select(t=>new RowFile(t.SpellId,t.Color.ToString(),t.Key,true,9999,60000,true,0)).ToList();
var file1=new ProfileFile(4,text,12,12,35,12,10,15,1500,sampleRows,1,0,true);
var stored1=ProfileCodec.Read(ProfileCodec.Serialize(file1));
var fastStored=ProfileCodec.Read(ProfileCodec.Serialize(file1 with {Interval=5}));
Check(fastStored.File.Interval==5 && fastStored.Profile.Triggers.Count==21,"5ms profile save/load");
var legacy=ProfileCodec.Read(ProfileCodec.Serialize(file1 with {Version=3,Interval=50,Gcd=1500,Jitter=200}));
Check(legacy.File.Interval==50 && legacy.Profile.Triggers.Count==21,"legacy profile settings import; legacy timing ignored by clicker");
Check(stored1.Profile.Triggers.All(t=>t.Enabled) && stored1.File.Interval==15,"stored profile rows/interval");
var profileNode=JsonNode.Parse(text[12..])!.AsObject();
profileNode["identity"]!["name"]="Other"; profileNode["identity"]!["specID"]=262; profileNode["identity"]!["color"]="#123456";
var text2="APIX_EXPORT:"+profileNode.ToJsonString();
var file2=file1 with {Export=text2};
var stored2=ProfileCodec.Read(ProfileCodec.Serialize(file2));
var picture2=Picture(180,100,(30,12,20,target.Color),(53,12,20,stored2.Profile.Identity!.Color));
var picked=ProfileLocator.Find(picture2,[stored1,stored2],10,3);
Check(picked.State==LocateState.Found && picked.Profile?.Profile.Identity?.Name=="Other", "select matching identity profile");
var noMatch=Picture(180,100,(30,12,20,target.Color));
Check(ProfileLocator.Find(noMatch,[stored1,stored2],10,3).State==LocateState.NotFound,"unknown identity not selected");
profileNode["identity"]!["color"]="#6BFAC0";
var collisionFile=file1 with {Export="APIX_EXPORT:"+profileNode.ToJsonString()};
var collision=ProfileCodec.Read(ProfileCodec.Serialize(collisionFile));
var overlapPick=ProfileLocator.Find(photo,[stored1,collision],10,3);
Check(overlapPick.State==LocateState.Found && overlapPick.Profile?.Profile.Identity?.StableKey==stored1.Profile.Identity!.StableKey,"overlapping identity colours resolve to the closest profile");
Check(ProfileLocator.Find(picture2,[stored1,collision,stored2],10,3).Profile?.Profile.Identity?.StableKey==stored2.Profile.Identity!.StableKey,"unrelated overlapping profiles do not block unique active identity");
Check(ProfileLocator.FindSelected(photo,[stored1,collision],stored1.Profile.Identity!.StableKey,10,3).Profile?.Profile.Identity?.StableKey==stored1.Profile.Identity!.StableKey,"manual selection uses chosen profile despite identity overlap");
Check(ProfileLocator.FindSelected(photo,[stored1,collision],collision.Profile.Identity!.StableKey,10,3).Profile?.Profile.Identity?.StableKey==collision.Profile.Identity!.StableKey,"manual selection can choose the other overlapping profile");
Check(ProfileLocator.FindSelected(noMatch,[stored1,collision],stored1.Profile.Identity!.StableKey,10,3).State==LocateState.NotFound,"manual selection still requires expected identity signal");
Check(ProfileLocator.FindSelected(photo,[stored1,collision],"missing",10,3).State==LocateState.Invalid,"manual selection does not fall back to a different profile");
profileNode["identity"]!["color"]="#010101";
var stale=ProfileCodec.Read(ProfileCodec.Serialize(file1 with {Export="APIX_EXPORT:"+profileNode.ToJsonString()}));
profileNode["identity"]!["color"]="#6BFAC0";
Check(ProfileLocator.Find(picture2,[stale,stored1,stored2],10,3).Profile?.Profile.Identity?.StableKey==stored2.Profile.Identity!.StableKey,"unlocatable profile does not block the active identity");

var tmp=Path.Combine(Path.GetTempPath(),"apix-tests-"+Guid.NewGuid().ToString("N"));
try {
    var lib=new ProfileLibrary(tmp); lib.Save(file1); lib.Save(file2);
    var loaded=lib.LoadAll(); Check(loaded.Profiles.Count==2 && loaded.Errors.Count==0,"save and reload two profiles");
    lib.Save(file1 with {Interval=17});
    loaded=lib.LoadAll(); Check(loaded.Profiles.Count==2 && loaded.Profiles.Any(p=>p.Profile.Identity?.Name=="Test" && p.File.Interval==17),"replace only matching profile");
    string badPath=Path.Combine(tmp,"bad.json");
    File.WriteAllText(badPath,"not json");
    loaded=lib.LoadAll(); Check(loaded.Profiles.Count==2 && loaded.Errors.Count==1,"invalid profile surfaced");
    File.Delete(badPath);
    File.WriteAllText(Path.Combine(tmp,"copy.json"),ProfileCodec.Serialize(file1));
    loaded=lib.LoadAll(); Check(loaded.Profiles.Count==2 && loaded.Errors.Count==0,"duplicate character file keeps first without errors");
    File.Delete(Path.Combine(tmp,"copy.json"));
} finally { if(Directory.Exists(tmp)) Directory.Delete(tmp,true); }
try { ProfileCodec.Read(ProfileCodec.Serialize(file1 with {Rows=sampleRows.Take(1).ToList()})); throw new Exception("Expected missing rows rejection"); } catch(ImportException) {passed++;}
// Restart: previously imported profiles can start a paused identity search, never an arbitrary profile.
Check(ProfileStartup.Decide(false,0,false)==ProfileStartChoice.NoProfiles,"empty library requires first import");
Check(ProfileStartup.Decide(false,1,false)==ProfileStartChoice.SearchSaved,"one saved profile starts search without import");
Check(ProfileStartup.Decide(false,2,false)==ProfileStartChoice.SearchSaved,"multiple saved profiles start search, no guess");
Check(ProfileStartup.Decide(true,2,false)==ProfileStartChoice.UseCurrent,"current profile retained");
Check(ProfileStartup.Decide(false,0,true)==ProfileStartChoice.LibraryError,"library with only corrupt files blocks start");
Check(ProfileStartup.Decide(false,2,true)==ProfileStartChoice.SearchSaved && ProfileStartup.Decide(true,2,true)==ProfileStartChoice.UseCurrent,"corrupt duplicates never block the healthy profiles");
Check(ProfileLocator.Find(picture2,[stored1,stored2],10,3).Profile?.Profile.Identity?.Name=="Other","restart search selects active identity not first saved profile");
Check(ProfileLocator.Find(noMatch,[stored1,stored2],10,3).Profile is null,"restart search cannot select unknown identity");
// Installer operates only inside AddOns/Apix; test safe update and rollback.
var game=Path.Combine(Path.GetTempPath(),"apix-installer-tests-"+Guid.NewGuid().ToString("N"));
try {
    Directory.CreateDirectory(game);
    Check(!AddonInstaller.IsGameRoot(game),"reject missing wow executable");
    File.WriteAllText(Path.Combine(game,"Wow-64.exe"),"test executable");
    Check(AddonInstaller.IsGameRoot(game),"recognize game root");
    Directory.CreateDirectory(Path.Combine(game,"Data"));
    Directory.CreateDirectory(Path.Combine(game,"Interface","AddOns","Apix"));
    Directory.CreateDirectory(Path.Combine(game,"WTF"));
    Check(AddonInstaller.NormalizeGameRoot(Path.Combine(game,"Interface"))==game,"normalize Interface to game root");
    Check(AddonInstaller.NormalizeGameRoot(Path.Combine(game,"Interface","AddOns"))==game,"normalize AddOns to game root");
    Check(AddonInstaller.NormalizeGameRoot(Path.Combine(game,"Interface","AddOns","Apix"))==game,"normalize Apix to game root");
    File.Delete(Path.Combine(game,"Wow-64.exe"));
    Check(AddonInstaller.IsGameRoot(game),"renamed executable accepted with WoW folders");
    var bundle=AddonInstaller.Files.ToDictionary(n=>n,n=>System.Text.Encoding.UTF8.GetBytes("new "+n));
    bundle["Apix.toc"]=System.Text.Encoding.UTF8.GetBytes("## Interface: 70300\n## Version: "+AddonInstaller.RequiredVersion+"\n"+string.Join("\n",AddonInstaller.Files.Take(AddonInstaller.Files.Count-1))+"\n");
    bundle["TargetConfig.lua"]=System.Text.Encoding.UTF8.GetBytes("ApixTargetConfig = { version = 1, enabled = false, npcName = \"Взрывчатка скверны\" }\n");
    var addons=Path.Combine(game,"Interface","AddOns");
    var addonTarget=Path.Combine(addons,"Apix");
    Directory.CreateDirectory(addonTarget); Directory.CreateDirectory(Path.Combine(addons,"OtherAddon"));
    Directory.CreateDirectory(Path.Combine(game,"WTF"));
    File.WriteAllText(Path.Combine(game,"WTF","saved.txt"),"saved settings");
    File.WriteAllText(Path.Combine(addons,"OtherAddon","keep.txt"),"other addon");
    File.WriteAllText(Path.Combine(addonTarget,"custom.txt"),"custom");
    File.WriteAllText(Path.Combine(addonTarget,"Config.lua"),"old config");
    File.WriteAllText(Path.Combine(addonTarget,"TargetConfig.lua"),"user target config");
    var bad=bundle.Where(x=>x.Key!="Core.lua").ToDictionary(x=>x.Key,x=>x.Value);
    try { AddonInstaller.Install(game,bad); throw new Exception("expected incomplete payload error"); } catch(InvalidOperationException) {passed++;}
    Check(File.ReadAllText(Path.Combine(addonTarget,"Config.lua"))=="old config","no changes with incomplete bundle");
    string destination=AddonInstaller.Install(game,bundle);
    Check(destination==addonTarget && AddonInstaller.Files.Where(n=>n!="TargetConfig.lua").All(n=>File.ReadAllBytes(Path.Combine(addonTarget,n)).SequenceEqual(bundle[n])),"install addon files");
    Check(File.ReadAllText(Path.Combine(addonTarget,"TargetConfig.lua"))=="user target config","installer preserves user target config");
    string writtenTarget=AddonInstaller.WriteTargetConfig(game,true,"NPC Test");
    string targetLua=File.ReadAllText(writtenTarget);
    Check(targetLua.Contains("enabled = true") && targetLua.Contains("npcName = \\"NPC Test\\""),"target config writes enabled state and exact NPC name");
    string savedTargetConfig=targetLua;
    Check(AddonInstaller.Install(Path.Combine(game,"Interface","AddOns"),bundle)==addonTarget,"install when AddOns directory selected");
    Check(File.ReadAllText(Path.Combine(addonTarget,"TargetConfig.lua"))==savedTargetConfig,"addon upgrade preserves desktop target settings");
    Check(File.ReadAllText(Path.Combine(game,"WTF","saved.txt"))=="saved settings" && File.ReadAllText(Path.Combine(addons,"OtherAddon","keep.txt"))=="other addon" && File.ReadAllText(Path.Combine(addonTarget,"custom.txt"))=="custom","preserve settings other addons and extra files");
    var changed=bundle.ToDictionary(x=>x.Key,x=>x.Value.ToArray());
    changed["Utils.lua"]=System.Text.Encoding.UTF8.GetBytes("update utils");
    changed["Config.lua"]=System.Text.Encoding.UTF8.GetBytes("update config");
    try { AddonInstaller.Install(game,changed,n=>{ if(n=="Identity.lua") throw new IOException("injected failure"); }); throw new Exception("expected failure"); } catch(IOException ex) {Check(ex.Message.Contains("восстановлены"),"rollback reported");}
    Check(AddonInstaller.Files.Where(n=>n!="TargetConfig.lua").All(n=>File.ReadAllBytes(Path.Combine(addonTarget,n)).SequenceEqual(bundle[n])),"rollback all changed addon files");
    Check(File.ReadAllText(Path.Combine(addonTarget,"TargetConfig.lua"))==savedTargetConfig,"rollback leaves target settings untouched");
    Check(!Directory.GetDirectories(addons,".apix-install-*").Any(),"staging removed after rollback");
    var corrupt=bundle.ToDictionary(x=>x.Key,x=>x.Value.ToArray());
    corrupt["Apix.toc"]=System.Text.Encoding.UTF8.GetBytes("## Interface: 70300\n../evil.lua\n");
    try { AddonInstaller.Install(game,corrupt); throw new Exception("expected invalid toc"); } catch(InvalidOperationException) {passed++;}
    Check(File.ReadAllBytes(Path.Combine(addonTarget,"Apix.toc")).SequenceEqual(bundle["Apix.toc"]),"bad toc causes no changes");
    Directory.Delete(addonTarget,true); Directory.CreateDirectory(addonTarget);
    try { AddonInstaller.Install(game,changed,n=>{ if(n=="Identity.lua") throw new IOException("injected failure"); }); throw new Exception("expected failure"); } catch(IOException) {passed++;}
    Check(!AddonInstaller.Files.Any(n=>File.Exists(Path.Combine(addonTarget,n))),"rollback removes newly created files");
} finally { if(Directory.Exists(game)) Directory.Delete(game,true); }
// --- «Взрывоопасный»: marker discovery is pure, confident and fail-closed. ---
Check(ExplosiveTargeting.AffixName=="Взрывоопасный" && ExplosiveTargeting.ObjectName=="Взрывчатка скверны" && ExplosiveTargeting.MarkerHex=="#80FF00","explosive names and marker colour are fixed");
Check(!ExplosiveTargeting.ConflictsWith(profile.Triggers.Select(t=>t.Color).Append(profile.Identity!.Color)),"marker stays clear of the fixture palette");
Check(ExplosiveTargeting.ConflictsWith([new Rgb(132,251,4)]),"near-marker reserved colour is a conflict");
Check(ExplosiveTargeting.Find(Picture(160,120),[],10) is null,"no marker means no target");
var markerHit=ExplosiveTargeting.Find(Picture(160,120,(60,40,14,ExplosiveTargeting.Marker)),[],10);
Check(markerHit is {CenterX:67,CenterY:47,Pixels:196},"marker square located exactly");
var noise=Picture(160,120,Enumerable.Range(0,40).Select(i=>(10+(i%20)*3,80+(i/20)*7,1,ExplosiveTargeting.Marker)).ToArray());
Check(ExplosiveTargeting.Find(noise,[],10) is null,"scattered pixels are not a nameplate");
var hollow=Picture(160,120,(60,40,14,ExplosiveTargeting.Marker),(63,43,8,new Rgb(70,70,70)));
Check(ExplosiveTargeting.Find(hollow,[],10) is null,"hollow outline is not a confident marker");
var two=Picture(160,120,(20,60,8,ExplosiveTargeting.Marker),(100,30,18,ExplosiveTargeting.Marker));
Check(ExplosiveTargeting.Find(two,[],10) is {CenterX:109,CenterY:39},"largest confident marker wins");
Check(ExplosiveTargeting.Find(Picture(160,120,(60,40,14,ExplosiveTargeting.Marker)),[new Rgb(132,251,4)],10) is null,"palette clash fails closed");
string configLua=File.ReadAllText(Path.Combine(fixtureDir.FullName,"Config.lua"));
Check(configLua.Contains("ApixTargetConfig"),"Config.lua reads generated target config");
Check(configLua.Contains("enabled=targetConfig.enabled==true"),"Config.lua applies target enable state");
Check(configLua.Contains("npcName=type(targetConfig.npcName)=='string'"),"Config.lua applies exact NPC name");
Check(configLua.Contains("marker='#80FF00'"),"Config.lua marker mirrors ExplosiveTargeting");
string targetConfigLua=File.ReadAllText(Path.Combine(fixtureDir.FullName,"TargetConfig.lua"));
Check(targetConfigLua.Contains("ApixTargetConfig") && targetConfigLua.Contains("enabled = false"),"default target config is disabled safely");
string renderedTarget=TargetConfigWriter.Render(true,"  Взрывчатка скверны  ");
Check(renderedTarget.Contains("enabled = true") && renderedTarget.Contains("npcName = \"Взрывчатка скверны\""),"target config trims and serializes NPC name");
Check(TargetConfigWriter.Render(false,"NPC").Contains("enabled = false"),"target config serializes disabled state");
string trickyNpc="NPC "+(char)34+"Test"+(char)34+" "+(char)92+" Path";
string expectedLua="npcName = "+(char)34+"NPC "+(char)92+(char)34+"Test"+(char)92+(char)34+" "+(char)92+(char)92+" Path"+(char)34;
Check(TargetConfigWriter.Render(true,trickyNpc).Contains(expectedLua),"target config escapes Lua quotes and slashes");
try { TargetConfigWriter.NormalizeNpcName("  "); throw new Exception("expected empty NPC rejection"); } catch(ArgumentException) { passed++; }
try { TargetConfigWriter.NormalizeNpcName("NPC"+(char)10+"Injected = true"); throw new Exception("expected control character rejection"); } catch(ArgumentException) { passed++; }
string shellXaml=File.ReadAllText(Path.Combine(fixtureDir.FullName,"MainWindow.xaml"));
Check(shellXaml.Contains("Аддон Apix "+AddonInstaller.RequiredVersion),"shell addon badge follows RequiredVersion");
Check(shellXaml.Contains("x:Name=\"NavTargets\"") && shellXaml.Contains("x:Name=\"TargetSelectionPage\""),"dedicated target selection navigation page exists");
Check(shellXaml.Contains("x:Name=\"ExplosiveTargetEnabledBox\"") && shellXaml.Contains("x:Name=\"ExplosiveNpcNameBox\""),"target page exposes enable switch and NPC name input");
Check(shellXaml.Contains("SaveTargetConfig_Click"),"target page saves config to addon");
Check(AddonInstaller.ReadTocVersion(File.ReadAllText(Path.Combine(fixtureDir.FullName,"Apix.toc")))==AddonInstaller.RequiredVersion,"Apix.toc version equals RequiredVersion");
// Launch gate reads folder/addon state without touching anything.
var versionDir=Path.Combine(Path.GetTempPath(),"apix-version-tests-"+Guid.NewGuid().ToString("N"));
try {
    Directory.CreateDirectory(versionDir);
    File.WriteAllText(Path.Combine(versionDir,"Wow-64.exe"),"test executable");
    Directory.CreateDirectory(Path.Combine(versionDir,"Interface"));
    var missing=AddonInstaller.CheckInstalled(versionDir);
    Check(missing.FolderValid && !missing.AddonPresent && !missing.Ok,"missing addon detected by the launch check");
    string addonDir=Path.Combine(versionDir,"Interface","AddOns","Apix"); Directory.CreateDirectory(addonDir);
    File.WriteAllText(Path.Combine(addonDir,"Apix.toc"),"## Interface: 70300\n## Version: 0.0.1\n");
    var outdated=AddonInstaller.CheckInstalled(versionDir);
    Check(outdated.AddonPresent && outdated.InstalledVersion=="0.0.1" && !outdated.VersionMatches && !outdated.Ok,"wrong addon version detected");
    File.WriteAllText(Path.Combine(addonDir,"Apix.toc"),"## Interface: 70300\n## Version: "+AddonInstaller.RequiredVersion+"\n");
    Check(AddonInstaller.CheckInstalled(versionDir).Ok,"matching addon version accepted");
    Check(AddonInstaller.ReadTocVersion("## notes: nothing here\n") is null,"toc without a version stays unknown");
    Check(!AddonInstaller.CheckInstalled(Path.Combine(versionDir,"missing-folder")).FolderValid,"invalid folder fails the gate");
} finally { if(Directory.Exists(versionDir)) Directory.Delete(versionDir,true); }
Console.WriteLine($"PASS: {passed} assertions (import, colors, identity matching, area, input plans, focus policy, hotkeys, click cadence, profile library/selection, addon installation/rollback, explosive targeting, addon version gate). No Windows APIs tested.");

internal static class CompatibilityProbe
{
    private sealed record Setting(int Id,string Key);
    private sealed record Old(int Version,string Export,int Tolerance,List<Setting> Rows);
    private sealed record New(int Version,string Export,int Tolerance,List<Setting> Rows,int Area=1,int Jitter=0);
    public static bool ReadLegacyProfile()
    {
        string json=System.Text.Json.JsonSerializer.Serialize(new Old(1,"test",10,[new(17364,"3")]));
        var p=System.Text.Json.JsonSerializer.Deserialize<New>(json);
        return p is {Version:1,Area:1,Jitter:0,Tolerance:10} && p.Rows.Count==1 && p.Rows[0].Id==17364;
    }
}
