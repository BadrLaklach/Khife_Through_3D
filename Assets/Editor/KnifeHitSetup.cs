// =====================================================================================================
//  LANTERN WARD - KnifeHitSetup.cs  (editor-only: lives in the Editor folder, never in a build)
//  ---------------------------------------------------------------------------------------------------
//  A three-line shim that keeps the project's original menu entry alive.
//  The game began as a knife-hit prototype ("Knife Hit") whose scene builder lived in this file. That
//  builder grew into LanternWardSetup.cs. This old entry still exists so that anyone used to it lands
//  in the same place:
//      Tools > Knife Hit > Create MVP Scene   ->   LanternWardSetup.CreateScene()
//  which is exactly what Tools > Lantern Ward > Rebuild Campaign Scene does. See that file.
// =====================================================================================================
using UnityEditor;

public static class KnifeHitSetup
{
    [MenuItem("Tools/Knife Hit/Create MVP Scene")]
    public static void CreateScene()
    {
        LanternWardSetup.CreateScene();
    }
}