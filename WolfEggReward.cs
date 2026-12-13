using System;
using System.Collections.Generic;
using HarmonyLib;

namespace MSInicial
{
    // Sem o Lobo espectral no jogo normal, o clone do Lobo (que agora e "o seu familiar") tambem deve dar o ovo
    // junto com a Chama Infinita. Em New Game Plus o proprio script ja da o ovo, entao nao duplica.
    internal static class WolfEggReward
    {
        internal static readonly Dictionary<GrantItemsAction, BaseItem> Pending = new Dictionary<GrantItemsAction, BaseItem>();

        internal static BaseItem EggFor(GrantItemsAction a)
        {
            if (a == null || a.Item == null || a.Item.name != "InfinityFlame") return null;
            var pc = PlayerController.Instance;
            if (pc == null || pc.NewGamePlus || pc.Monsters == null) return null;
            if (!StarterChoice.IsProxy(pc.Monsters.Familiar)) return null;
            var owner = a.ScriptOwner;
            if (owner == null || owner.gameObject.name.IndexOf("Wolf", StringComparison.OrdinalIgnoreCase) < 0) return null;
            foreach (var n in owner.Nodes)
            {
                var g = n as GrantItemsAction;
                if (g == null || g.Item == null) continue;
                var egg = g.Item.GetComponent<Egg>();
                if (egg != null) return egg;
            }
            Plugin.Log.LogWarning("[inicial] Script do Lobo sem ovo para conceder junto da Chama Infinita.");
            return null;
        }
    }

    [HarmonyPatch(typeof(GrantItemsAction), nameof(GrantItemsAction.StartNode))]
    internal static class Patch_Grant_Start
    {
        [HarmonyPostfix]
        private static void Postfix(GrantItemsAction __instance)
        {
            try
            {
                var egg = WolfEggReward.EggFor(__instance);
                if (egg == null) return;
                PlayerController.Instance.Inventory.AddItem(egg, 1, 0);
                WolfEggReward.Pending[__instance] = egg;
                Plugin.Log.LogInfo("[inicial] Ovo do Lobo concedido junto com a Chama Infinita (" + egg.GetName() + ").");
            }
            catch (Exception e) { Plugin.Log.LogError("[inicial] Erro ao conceder o ovo do Lobo: " + e); }
        }
    }

    [HarmonyPatch(typeof(GrantItemsAction), nameof(GrantItemsAction.StartNodeSkip))]
    internal static class Patch_Grant_Skip
    {
        [HarmonyPostfix]
        private static void Postfix(GrantItemsAction __instance)
        {
            try
            {
                var egg = WolfEggReward.EggFor(__instance);
                if (egg == null) return;
                PlayerController.Instance.Inventory.AddItem(egg, 1, 0);
                Plugin.Log.LogInfo("[inicial] Ovo do Lobo concedido (modo pular) junto com a Chama Infinita.");
            }
            catch (Exception e) { Plugin.Log.LogError("[inicial] Erro ao conceder o ovo do Lobo (pular): " + e); }
        }
    }

    // Depois do aviso da Chama Infinita, mostra o aviso do ovo e so entao continua o script.
    [HarmonyPatch(typeof(GrantItemsAction), "OnPopupClosed")]
    internal static class Patch_Grant_PopupClosed
    {
        [HarmonyPrefix]
        private static bool Prefix(GrantItemsAction __instance)
        {
            BaseItem egg;
            if (!WolfEggReward.Pending.TryGetValue(__instance, out egg)) return true;
            WolfEggReward.Pending.Remove(__instance);
            try
            {
                var next = AccessTools.Method(typeof(GrantItemsAction), "OnPopupClosed");
                PopupController.Instance.ShowReceiveItem(egg, 1, false,
                    new PopupController.PopupDelegate(() => next.Invoke(__instance, null)), 0);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[inicial] Erro ao mostrar o aviso do ovo: " + e);
                return true;
            }
        }
    }
}
