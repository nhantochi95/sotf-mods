using System.Collections; using TheForest.Utils; using UnityEngine;
namespace HouseTestHarness;
// Built with -p:NoMod=true: the same world opened without the house mod
public partial class HouseTestHarness
{
    static IEnumerator Design() { yield break; }
    static IEnumerator Design2()
    {
        Cmd("settimeofday 11", "enemies off"); var where = LoadPos("design"); Goto(where + new Vector3(-9, 2, 0)); yield return new WaitForSeconds(5f); Floors(where);
    }
}
