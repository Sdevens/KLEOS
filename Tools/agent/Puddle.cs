using System.Reflection;
using UnityEngine;
using SurvivalGame.Magic;
using SurvivalGame.Player;
using SurvivalGame.AI;
public static class PuddleTest {
  public static string Run() {
    var pm = Object.FindObjectsByType<PlayerMagic>(FindObjectsInactive.Exclude)[0];
    var tr = pm.transform; Vector3 fwd = tr.forward;
    var spell = SpellBook.Get(God.Poseidon);
    var wave = typeof(PlayerMagic).GetMethod("TidalWave", BindingFlags.NonPublic|BindingFlags.Instance);
    Vector3 spot = tr.position + fwd * (spell.Range * 0.72f);
    var mob = SurvivalGame.DevTools.Dev.SpawnMob("Spartoi", spot + Vector3.up * 0.5f, 1f);
    var r = wave.Invoke(pm, new object[]{ spell, fwd });
    var puddles = typeof(PlayerMagic).GetField("Puddles", BindingFlags.NonPublic|BindingFlags.Static).GetValue(null) as System.Collections.IList;
    return "wave ok=" + r + " puddles=" + puddles.Count + " mob=" + (mob!=null) + " at " + spot;
  }
  public static string Check() {
    var f = typeof(MobBrain).GetField("_slowedUntil", BindingFlags.NonPublic|BindingFlags.Instance);
    var puddles = typeof(PlayerMagic).GetField("Puddles", BindingFlags.NonPublic|BindingFlags.Static).GetValue(null) as System.Collections.IList;
    string o = "puddles=" + puddles.Count;
    if (puddles.Count > 0) { var pf = puddles[0].GetType().GetField("Position"); o += " at " + pf.GetValue(puddles[0]); }
    foreach (var mob in Object.FindObjectsByType<MobBrain>(FindObjectsInactive.Exclude)) {
      var ht = mob.GetComponent<SurvivalGame.Combat.HitTarget>();
      o += "\n mob " + mob.name + " pos " + mob.transform.position + " latest " + (ht!=null? ht.LatestPosition.ToString():"-") + " slowedUntil=" + f.GetValue(mob) + " now=" + Time.time + " agent=" + mob.GetComponent<UnityEngine.AI.NavMeshAgent>().speed;
    }
    return o;
  }
}
public static class PuddleShock {
  public static string Run() {
    var pm = Object.FindObjectsByType<PlayerMagic>(FindObjectsInactive.Exclude)[0];
    var puddles = typeof(PlayerMagic).GetField("Puddles", BindingFlags.NonPublic|BindingFlags.Static).GetValue(null) as System.Collections.IList;
    var pud = puddles[0]; Vector3 pos = (Vector3)pud.GetType().GetField("Position").GetValue(pud);
    var mobs = new System.Collections.Generic.List<MobBrain>();
    for (int i = 0; i < 2; i++) mobs.Add(SurvivalGame.DevTools.Dev.SpawnMob("Hoplite", pos + new Vector3(i * 2f - 1f, 0.3f, 0f), 1f));
    var far = SurvivalGame.DevTools.Dev.SpawnMob("Hoplite", pos + new Vector3(15f, 0.3f, 0f), 1f);
    var m = typeof(PlayerMagic).GetMethod("Electrocute", BindingFlags.NonPublic|BindingFlags.Instance);
    var h = new System.Collections.Generic.List<float>();
    foreach (var b in mobs) h.Add(b.GetComponent<SurvivalGame.Combat.Health>().Current);
    float farBefore = far.GetComponent<SurvivalGame.Combat.Health>().Current;
    m.Invoke(pm, new object[]{ pud, null, 10f, Vector3.forward, SurvivalGame.Combat.HitReaction.None });
    string o = "";
    for (int i = 0; i < 2; i++) o += $" mob{i}: {h[i]} -> {mobs[i].GetComponent<SurvivalGame.Combat.Health>().Current};";
    o += $" far: {farBefore} -> {far.GetComponent<SurvivalGame.Combat.Health>().Current}";
    return o;
  }
}
