// Editor state for agents: play mode, compiling, QA runner status.
return "playing=" + UnityEditor.EditorApplication.isPlaying + " compiling=" + UnityEditor.EditorApplication.isCompiling
    + " qa=" + SurvivalGame.DevTools.QA.QaRunner.Status;
