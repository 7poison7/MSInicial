using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace MSInicial
{
    [BepInPlugin(PluginInfo.Guid, PluginInfo.Name, PluginInfo.Version)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static BepInEx.Configuration.ConfigEntry<int> CfgSlots;
        internal static BepInEx.Configuration.ConfigEntry<float> CfgSpacing;
        public static Plugin Instance { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            CfgSlots = Config.Bind("Fila", "MonstrosNaTela", 10,
                new BepInEx.Configuration.ConfigDescription("Quantos monstros aparecem ao mesmo tempo na tela de escolha (5 a 12).",
                    new BepInEx.Configuration.AcceptableValueRange<int>(5, 12)));
            CfgSpacing = Config.Bind("Fila", "Espacamento", 46f,
                new BepInEx.Configuration.ConfigDescription("Distancia horizontal entre os monstros, em unidades do jogo (20 a 60).",
                    new BepInEx.Configuration.AcceptableValueRange<float>(20f, 60f)));
            _harmony = new Harmony(PluginInfo.Guid);
            _harmony.PatchAll();

            Log.LogInfo(PluginInfo.Name + " v" + PluginInfo.Version + " carregado.");
        }

        private void OnDestroy()
        {
            if (_harmony != null) _harmony.UnpatchSelf();
            Instance = null;
        }
    }

    public static class PluginInfo
    {
        public const string Guid = "com.lau.msinicial";
        public const string Name = "MSInicial";
        public const string Version = "1.0.1";
    }
}
