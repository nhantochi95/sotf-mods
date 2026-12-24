using Mono.Cecil;
using var mod = ModuleDefinition.ReadModule(@"D:\SteamLibrary\steamapps\common\Sons Of The Forest\_Redloader\Game\UnityEngine.CoreModule.dll");
var t = mod.Types.First(x => x.Name == "Texture2D");
foreach (var m in t.Methods.Where(x => x.Name == "LoadRawTextureData"))
    Console.WriteLine($"  {m.Name}({string.Join(", ", m.Parameters.Select(p => p.ParameterType.Name + " " + p.Name))})");
