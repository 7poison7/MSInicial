using System;
using HarmonyLib;
using UnityEngine;

namespace MSInicial
{
    // Marcador: faz o jogo "ler" o monstro escolhido (que nao e espectral) como o familiar Lobo.
    // Todo codigo do jogo que faz Familiar.GetComponent<MonsterFamiliar>() passa a funcionar.
    public class StarterProxy : MonsterFamiliar { }

    internal static class StarterChoice
    {
        internal static bool IsProxy(Monster m)
        {
            return m != null && m.GetComponent<StarterProxy>() != null;
        }

        internal static void ApplyProxy(Monster m)
        {
            if (m == null || m.GetComponent<MonsterFamiliar>() != null) return;
            var p = m.gameObject.AddComponent<StarterProxy>();
            p.FamiliarType = EFamiliar.Wolf;
            p.FamiliarTypeName = m.Name;
            p.PredefinedName = m.Name;
            Plugin.Log.LogInfo("[inicial] Marcador StarterProxy (le como Lobo) aplicado em " + m.GetName() + ".");
        }

        // Replica de KeepersIntro.ConfirmSelectFamiliar para monstro comum (o original estoura em New Game Plus).
        internal static void ConfirmCommon(KeepersIntro k, GameObject prefab)
        {
            var pc = PlayerController.Instance;
            var mm = pc.Monsters;
            var proto = prefab.GetComponent<Monster>();
            Monster chosen = null;
            if (pc.NewGamePlus)
            {
                foreach (Monster item in mm.AllMonster)
                {
                    if (item == null || item.ID != proto.ID) continue;
                    chosen = item;
                    if (mm.FarmMonsters.Contains(item))
                    {
                        mm.FarmMonsters.Remove(item);
                        if (mm.Active.Count < 6) mm.Active.Add(item);
                        else mm.Inactive.Add(item);
                    }
                    break;
                }
                if (chosen == null)
                {
                    chosen = mm.AddMonsterByPrefab(prefab, EShift.Normal);
                    ProgressManager.Instance.EncounteredMonster(chosen);
                    for (int i = 0; i < pc.Inventory.Eggs.Count; i++)
                    {
                        if (pc.Inventory.Eggs[i].Egg.Monster == prefab)
                        {
                            pc.Inventory.Eggs.RemoveAt(i);
                            break;
                        }
                    }
                }
            }
            else
            {
                chosen = mm.AddMonsterByPrefab(prefab, EShift.Normal);
            }
            mm.Familiar = chosen;
            ApplyProxy(chosen);
            pc.Follower.Monster = mm.Familiar;
            ProgressManager.Instance.SetBool("FamiliarChoiceCompleted");
            foreach (SelectFamiliarButton b in k.FamiliarButtons)
            {
                if (b == null || b.FamiliarSprite == null) continue;
                ColorTween.StartTween(b.FamiliarSprite, GameDefines.Gray, GameDefines.GrayZeroA, 1f);
                var ps = b.FamiliarSprite.transform.GetComponentsInChildren<ParticleSystem>();
                for (int j = 0; j < ps.Length; j++) ps[j].Stop();
            }
            var show = (Timer.TimeoutFunction)Delegate.CreateDelegate(typeof(Timer.TimeoutFunction), k, AccessTools.Method(typeof(KeepersIntro), "ShowKeepers"));
            Timer.StartTimer(k.gameObject, 2f, show);
            k.SelectFamiliarMenu.Close();
            ScaleTween.StartTween(k.FamiliarInfoRoot, Vector2.one, new Vector2(1f, 0f), 0.1f);
            PositionTween.StartTween(k.FamiliarInfoRoot, k.FamiliarInfoRoot.transform.localPosition, k.FamiliarInfoRoot.transform.localPosition + Vector3.left * 30f, 0.1f);
            Plugin.Log.LogInfo("[inicial] Escolha de monstro comum confirmada: " + chosen.GetName() + " (NG+=" + pc.NewGamePlus + ").");
        }
    }

    // Escolha de monstro comum: caminho proprio (o original so serve para espectrais).
    [HarmonyPatch(typeof(KeepersIntro), nameof(KeepersIntro.ConfirmSelectFamiliar))]
    internal static class Patch_Confirm_Common
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(KeepersIntro __instance)
        {
            if (!StarterQueue.Active) return true;
            try
            {
                var prefab = __instance.SelectFamiliarMenu.CurrentSelected.GetComponent<SelectFamiliarButton>().FamiliarPrefab;
                var m = prefab != null ? prefab.GetComponent<Monster>() : null;
                if (m == null || m.IsSpectralFamiliar) return true;
                StarterChoice.ConfirmCommon(__instance, prefab);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[inicial] Erro ao confirmar a escolha de monstro comum: " + e);
            }
            return false;
        }
    }

    // Ao carregar um save o monstro e recriado do prefab: recoloca o marcador no familiar que nao e espectral.
    [HarmonyPatch(typeof(MonsterManager), nameof(MonsterManager.LoadGame))]
    internal static class Patch_MonsterManager_Load
    {
        [HarmonyPostfix]
        private static void Postfix(MonsterManager __instance, bool newGamePlusSetup)
        {
            try
            {
                if (!newGamePlusSetup && __instance.Familiar != null) StarterChoice.ApplyProxy(__instance.Familiar);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[inicial] Erro ao recolocar o marcador no carregamento: " + e);
            }
        }
    }

    // FamiliarNPC compara o ID do familiar do jogador com o do prefab de cada NPC. Com o marcador, o NPC do Lobo
    // deve contar como "o seu familiar" (ele troca o Lobo espectral por um Lobo comum). Troca o ID so durante a chamada.
    internal static class NpcIdSwap
    {
        internal static void Begin(FamiliarNPC npc, out int state)
        {
            state = int.MinValue;
            var fam = PlayerController.Instance != null && PlayerController.Instance.Monsters != null ? PlayerController.Instance.Monsters.Familiar : null;
            if (!StarterChoice.IsProxy(fam) || npc.FamiliarPrefab == null) return;
            var mf = npc.FamiliarPrefab.GetComponent<MonsterFamiliar>();
            if (mf == null || mf.FamiliarType != EFamiliar.Wolf) return;
            state = fam.ID;
            fam.ID = npc.FamiliarPrefab.GetComponent<Monster>().ID;
        }

        internal static void End(int state)
        {
            if (state == int.MinValue) return;
            var fam = PlayerController.Instance.Monsters.Familiar;
            if (fam != null) fam.ID = state;
        }
    }

    [HarmonyPatch(typeof(FamiliarNPC), nameof(FamiliarNPC.UpdateFamiliarVisuals))]
    internal static class Patch_FamiliarNPC_Update
    {
        [HarmonyPrefix]
        private static void Prefix(FamiliarNPC __instance, out int __state) { NpcIdSwap.Begin(__instance, out __state); }
        [HarmonyFinalizer]
        private static void Finalizer(int __state) { NpcIdSwap.End(__state); }
    }

    [HarmonyPatch(typeof(FamiliarNPC), nameof(FamiliarNPC.GetMonsterPrefab))]
    internal static class Patch_FamiliarNPC_Prefab
    {
        [HarmonyPrefix]
        private static void Prefix(FamiliarNPC __instance, out int __state) { NpcIdSwap.Begin(__instance, out __state); }
        [HarmonyFinalizer]
        private static void Finalizer(int __state) { NpcIdSwap.End(__state); }
    }

    // Arte grande do familiar na cena de nomear: o original escolhe "Spectral Wolf" (pelo marcador). Troca pelo sprite do monstro.
    [HarmonyPatch(typeof(KeepersIntro), "HideOtherKeepers", new Type[] { typeof(bool) })]
    internal static class Patch_KeepersIntro_HideOthers
    {
        [HarmonyPostfix]
        private static void Postfix(KeepersIntro __instance)
        {
            try
            {
                var fam = PlayerController.Instance.Monsters.Familiar;
                if (!StarterChoice.IsProxy(fam) || fam.Sprite == null) return;
                var big = __instance.FamiliarBig.GetComponent<tk2dSprite>();
                float before = big.GetUntrimmedBounds().size.y;
                // Prefere a arte detalhada do bestiario (colecao do Portrait do MonsterJournal, indexada pelo nome do monstro).
                bool usedPortrait = false;
                var ui = UIController.Instance;
                var journal = ui != null && ui.IngameMenu != null ? ui.IngameMenu.MonsterJournal : null;
                if (journal == null)
                {
                    var all = Resources.FindObjectsOfTypeAll<MonsterJournal>();
                    if (all != null && all.Length > 0) journal = all[0];
                }
                if (journal != null && journal.Portrait != null && journal.Portrait.Collection != null)
                {
                    int pid = journal.Portrait.Collection.GetSpriteIdByName(fam.Name, -1);
                    if (pid >= 0)
                    {
                        big.SetSprite(journal.Portrait.Collection, pid);
                        usedPortrait = true;
                    }
                }
                if (!usedPortrait) big.SetSprite(fam.Sprite.Collection, fam.Sprite.spriteId);
                Plugin.Log.LogInfo("[inicial] Arte grande do familiar: " + (usedPortrait ? "retrato do bestiario" : "sprite padrao (sem retrato)") + " de " + fam.GetName() + ".");
                float after = big.GetUntrimmedBounds().size.y;
                if (after > 0.01f && before > 0.01f)
                {
                    float f = Mathf.Clamp(before / after, 0.5f, 8f);
                    var s = __instance.FamiliarBig.transform.localScale;
                    __instance.FamiliarBig.transform.localScale = new Vector3(s.x * f, s.y * f, s.z);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[inicial] Erro ao trocar a arte grande do familiar: " + e);
            }
        }
    }
}
