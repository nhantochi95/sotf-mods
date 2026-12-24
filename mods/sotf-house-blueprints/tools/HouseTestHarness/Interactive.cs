using System.Collections; using Construction; using Sons.Crafting.Structures; using SonsSdk; using TheForest.Player.Actions; using TheForest.Utils; using UnityEngine;
namespace HouseTestHarness;
public partial class HouseTestHarness
{
    static void Screen(string name) => Try("screen", () => ScreenCapture.CaptureScreenshot(Path.Combine(Out, name + ".png")));
    static int _shots; static Vector3 _placed;
    // the way a player does it: aim the ghost, confirm, cancel
    static IEnumerator Place()
    {
        Cmd("godmode on", "settimeofday 11", "enemies off");
        yield return FindOpen(); var at = _open; Try("r30", () => { var r = ConstructionTools.GetRecipe(30); L($"vanilla30 min={r._minPlaceDistance} mult={r._maxDistanceMultiplier}"); });
        foreach (var id in new[] { 30, 770110, 770100 })
        {
            Goto(at + new Vector3(-8, 1.5f, 0)); yield return new WaitForSeconds(2.5f);
            Try("look", () => { LocalPlayer.Transform.rotation = Quaternion.Euler(0, 90, 0); });
            var act = LocalPlayer.SpecialActions.GetComponentInChildren<PlayerStructurePlaceAction>();
            L($"== {id} enter={ConstructionTools.PlaceStructureInteractive(id)}"); yield return new WaitForSeconds(2.5f);
            var op = act._defaultPlaceOperation; var eye = new GameObject("eye").transform; eye.position = LocalPlayer.Transform.position + Vector3.up * 1.7f; var oldRay = op._rayTransform; op._rayTransform = eye;
            L($"  max range={op._maxPlacementRange}"); var bestPitch = 30f;
            foreach (var pitch in new[] { 40f, 25f, 15f, 10f, 6f, 3f })
            {
                eye.rotation = Quaternion.LookRotation(at + Vector3.up * 1.5f - eye.position) * Quaternion.identity; eye.rotation = Quaternion.Euler(pitch, eye.eulerAngles.y, 0); yield return new WaitForSeconds(.4f);
                var pv = op.PreviewStructureNode; L($"  pitch {pitch}: distance={(pv ? Vector3.Distance(pv.transform.position, LocalPlayer.Transform.position) : -1):0.0} valid={op.HasValidPlacementTarget} ghost ok={op.ShowGhostAsValid}"); if (op.ShowGhostAsValid) bestPitch = pitch;
            }
            eye.rotation = Quaternion.Euler(bestPitch, eye.eulerAngles.y, 0); yield return new WaitForSeconds(.5f);
            Screen("aim_" + id); { var pv = op.PreviewStructureNode; if (pv) yield return Shot("aim_side_" + id, pv.transform.position + new Vector3(-12, 6, 9), pv.transform.position + Vector3.up * 2); } yield return new WaitForSeconds(.5f);
            L($" mode={act.InPlacementMode} player={LocalPlayer.Transform.position} fwd={LocalPlayer.Transform.forward}");
            foreach (var n in UnityEngine.Object.FindObjectsOfType<StructureCraftingNode>()) if (Vector3.Distance(n.transform.position, at) < 40) L($"  node before {n.name} {n.transform.position} active={n._isActive}");
            Try("confirm", () => act.OnPlaceStructureNode()); yield return new WaitForSeconds(2f);
            op._rayTransform = oldRay; L($" mode after={act.InPlacementMode}"); if (act.InPlacementMode) Try("exit", () => act.ExitPlacementMode());
            StructureCraftingNode mine = null;
            foreach (var n in UnityEngine.Object.FindObjectsOfType<StructureCraftingNode>()) if (Vector3.Distance(n.transform.position, at) < 40) { L($"  node after {n.name} {n.transform.position} ground={n.transform.position.y - Terrain.activeTerrain.SampleHeight(n.transform.position) - Terrain.activeTerrain.transform.position.y:0.00}"); if (n._recipe && n._recipe._id == id) mine = n; }
            yield return new WaitForSeconds(1f); Screen("placed_" + id); yield return new WaitForSeconds(.5f);
            if (mine) { _placed = mine.transform.position; yield return Shot("placed_side_" + id, mine.transform.position + new Vector3(-12, 5, 9), mine.transform.position + Vector3.up * 2); 
                if (id != 770100) { Try("cancel", () => mine.CancelStructure()); continue; }
                foreach (var l in mine._craftingIngredientLinks) { Give(mine, l.Ingredient.ItemId, l.TotalCount); if (id == 770100) { yield return new WaitForSeconds(.3f); yield return Shot("grow_" + ++_shots, mine.transform.position + new Vector3(-13, 6, 10), mine.transform.position + Vector3.up * 2); } if (!mine) break; }
                if (id == 770100) { yield return new WaitForSeconds(3f); yield return Look("lodge", _placed); } }
        }
    }
}
