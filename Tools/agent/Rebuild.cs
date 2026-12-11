using UnityEngine;
public static class Rebuild {
  public static string Step(int n) {
    switch (n) {
      case 0: SurvivalGame.EditorTools.TrialWorldBuilder.BuildTunnelPrefab(); break;
      case 1: SurvivalGame.EditorTools.IslandBuilder.BuildIsland(); break;
      case 2: SurvivalGame.EditorTools.IslandContentBuilder.BuildOutskirts(); break;
      case 3: SurvivalGame.EditorTools.IslandContentBuilder.BuildCity(); break;
      case 4: SurvivalGame.EditorTools.IslandContentBuilder.BakeNavigation(); break;
      case 5: SurvivalGame.EditorTools.LadderBuilder.BuildLadders(); break;
      case 6: SurvivalGame.EditorTools.SceneShellBuilder.BuildAll(); break;
      case 7: SurvivalGame.EditorTools.NaturePlanter.Plant(); break;
      case 99: SurvivalGame.EditorTools.SceneShellBuilder.BuildAll(); break;
    }
    return "step " + n + " done";
  }
}
