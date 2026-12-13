using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MSInicial
{
    /// <summary>
    /// Fase 2: troca os 4 botoes de familiar da intro por uma fila de SlotCount slots em linha reta,
    /// com janela deslizante sobre todos os monstros (4 espectrais primeiro, depois o resto do bestiario).
    /// Escolher um monstro comum ainda esta BLOQUEADO nesta fase (Fase 3 implementa a leitura como Lobo).
    /// </summary>
    internal static class StarterQueue
    {
        public static int SlotCount = 10;
        public static float Spacing = 42f;

        private class Slot
        {
            public GameObject Root;
            public SelectFamiliarButton Button;
            public GameObject SpriteGO;
            public tk2dBaseSprite Sprite;
            public tk2dSpriteAnimator Anim;
            public MonsterVisuals Visuals;
            public float SpriteZ;
        }

        private static KeepersIntro intro;
        private static readonly List<GameObject> all = new List<GameObject>();
        private static readonly List<Slot> slots = new List<Slot>();
        private static int offset;

        public static bool Active
        {
            get { return slots.Count > 0 && intro != null; }
        }

        public static int Total
        {
            get { return all.Count; }
        }

        public static void Reset()
        {
            intro = null;
            all.Clear();
            slots.Clear();
            offset = 0;
        }

        public static void Build(KeepersIntro keepers)
        {
            Reset();
            SlotCount = Mathf.Clamp(Plugin.CfgSlots.Value, 5, 12);
            Spacing = Mathf.Clamp(Plugin.CfgSpacing.Value, 20f, 60f);
            if (keepers == null || GameController.Instance == null) return;
            if (GameModeManager.Instance != null && GameModeManager.Instance.BraveryMode)
            {
                Plugin.Log.LogInfo("[inicial] Bravery Mode: fila nao criada.");
                return;
            }
            if (ProgressManager.Instance.GetBool("FamiliarChoiceCompleted"))
            {
                Plugin.Log.LogInfo("[inicial] Escolha do familiar ja concluida: fila nao criada.");
                return;
            }

            var menu = keepers.SelectFamiliarMenu;
            var originals = keepers.FamiliarButtons;
            if (menu == null || originals == null || originals.Count == 0)
            {
                Plugin.Log.LogWarning("[inicial] Menu ou botoes originais ausentes: fila nao criada.");
                return;
            }

            // 1. Lista de monstros: 4 espectrais na ordem da tela, depois o restante do bestiario.
            foreach (var ob in originals)
            {
                if (ob != null && ob.FamiliarPrefab != null) all.Add(ob.FamiliarPrefab);
            }
            var journal = GameController.Instance.MonsterJournalList;
            if (journal != null)
            {
                foreach (var go in journal)
                {
                    if (go == null) continue;
                    var m = go.GetComponent<Monster>();
                    if (m == null || m.IsSpectralFamiliar) continue;
                    all.Add(go);
                }
            }
            if (all.Count < SlotCount)
            {
                Plugin.Log.LogWarning("[inicial] Poucos monstros na lista (" + all.Count + "): fila nao criada.");
                all.Clear();
                return;
            }

            // 2. Esconde os 4 botoes originais e esvazia o menu.
            menu.Clear();
            menu.Lists.Clear();
            foreach (var ob in originals)
            {
                if (ob == null) continue;
                if (ob.FamiliarSprite != null) ob.FamiliarSprite.SetActive(false);
                ob.gameObject.SetActive(false);
            }

            // 3. Cria os slots clonando o primeiro botao (inativo: nenhum Awake/Start roda no clone antes de limparmos).
            var tpl = originals[0];
            var parent = tpl.transform.parent;
            for (int k = 0; k < SlotCount; k++)
            {
                try
                {
                    var slot = CreateSlot(tpl, parent, k);
                    slots.Add(slot);
                    menu.AddMenuItem(slot.Button.MenuItem);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("[inicial] Falha ao criar o slot " + k + ": " + e);
                }
            }
            if (slots.Count != SlotCount)
            {
                Plugin.Log.LogError("[inicial] Slots criados: " + slots.Count + " de " + SlotCount + ". Fila abortada.");
                return;
            }

            intro = keepers;
            offset = 0;
            Refresh();

            // 4. Janela deslizante nas bordas.
            menu.SpecialBehaviorOnHorizontalBounds = true;
            menu.OnReachedBounds = OnReachedBounds;

            Plugin.Log.LogInfo("[inicial] Fila criada: " + all.Count + " monstros, " + SlotCount + " slots, espacamento " + Spacing + ".");
        }

        private static Slot CreateSlot(SelectFamiliarButton tpl, Transform parent, int k)
        {
            var root = UnityEngine.Object.Instantiate(tpl.gameObject, parent, false);
            root.name = "InicialSlot" + k;
            var sb = root.GetComponent<SelectFamiliarButton>();

            GameObject spriteGO = sb.FamiliarSprite;
            if (spriteGO == null || !spriteGO.transform.IsChildOf(root.transform))
            {
                Plugin.Log.LogInfo("[inicial] FamiliarSprite do slot " + k + " nao e filho do botao: criando copia propria.");
                spriteGO = UnityEngine.Object.Instantiate(tpl.FamiliarSprite, root.transform, false);
            }
            sb.FamiliarSprite = spriteGO;
            StripNpc(spriteGO);

            var item = sb.MenuItem != null ? sb.MenuItem : root.GetComponent<MenuListItem>();
            sb.MenuItem = item;
            var spr = spriteGO.GetComponent<tk2dBaseSprite>();
            if (item.boundingSprite != null && !item.boundingSprite.transform.IsChildOf(root.transform))
            {
                // referencia que aponta para fora do clone: usa o sprite do proprio slot
                item.boundingSprite = spr;
            }

            var slot = new Slot
            {
                Root = root,
                Button = sb,
                SpriteGO = spriteGO,
                Sprite = spr,
                Anim = spriteGO.GetComponent<tk2dSpriteAnimator>(),
                Visuals = spriteGO.GetComponent<MonsterVisuals>(),
                SpriteZ = spriteGO.transform.localPosition.z
            };

            float x = (k - (SlotCount - 1) / 2f) * Spacing;
            root.transform.localPosition = new Vector3(x, 0f, tpl.transform.localPosition.z);
            root.transform.localScale = Vector3.one;

            // ativa de dentro para fora; o Awake dos componentes roda quando o root ativa.
            spriteGO.SetActive(true);
            root.SetActive(true);
            return slot;
        }

        private static void StripNpc(GameObject go)
        {
            DestroyAll<NPCFollower>(go);
            DestroyAll<FamiliarNPC>(go);
            DestroyAll<NPC>(go);

            var children = new List<GameObject>();
            foreach (Transform c in go.transform)
            {
                if (c.GetComponent<ParticleSystem>() != null) children.Add(c.gameObject);
            }
            foreach (var g in children) UnityEngine.Object.DestroyImmediate(g);
        }

        private static void DestroyAll<T>(GameObject go) where T : Component
        {
            foreach (var c in go.GetComponents<T>())
            {
                try { UnityEngine.Object.DestroyImmediate(c); }
                catch (Exception e) { Plugin.Log.LogWarning("[inicial] Nao foi possivel remover " + typeof(T).Name + ": " + e.Message); }
            }
        }

        private static void Refresh()
        {
            for (int k = 0; k < slots.Count; k++)
            {
                try { Apply(slots[k], k, all[offset + k]); }
                catch (Exception e) { Plugin.Log.LogError("[inicial] Falha ao atualizar o slot " + k + " (" + all[offset + k].name + "): " + e); }
            }
        }

        private static void Apply(Slot s, int k, GameObject prefab)
        {
            s.Button.FamiliarPrefab = prefab;
            var monster = prefab.GetComponent<Monster>();
            var ps = prefab.GetComponent<tk2dBaseSprite>();
            var pa = prefab.GetComponent<tk2dSpriteAnimator>();
            if (ps != null) s.Sprite.SetSprite(ps.Collection, ps.spriteId);
            if (pa != null && s.Anim != null)
            {
                s.Anim.Library = pa.Library;
                s.Anim.Play("idle");
            }
            if (s.Visuals != null && s.Anim != null) s.Visuals.Init(monster, s.Anim, true);

            Bounds b = s.Sprite.GetUntrimmedBounds();
            const float sc = 1f; // tamanho padrao do jogo, sem reducao
            // metade esquerda olha para a direita, metade direita para a esquerda (como na tela original)
            float flip = k >= SlotCount / 2 ? -1f : 1f;
            s.SpriteGO.transform.localScale = new Vector3(sc * flip, sc, 1f);
            s.SpriteGO.transform.localPosition = new Vector3(-flip * sc * b.center.x, -sc * (b.center.y - b.extents.y), s.SpriteZ);
        }

        private static void OnReachedBounds(int dir)
        {
            try
            {
                if (!Active) return;
                var menu = intro.SelectFamiliarMenu;
                int max = all.Count - SlotCount;
                bool wrapped = false;
                if (dir > 0)
                {
                    if (offset < max) offset++;
                    else { offset = 0; wrapped = true; }
                }
                else
                {
                    if (offset > 0) offset--;
                    else { offset = max; wrapped = true; }
                }
                Refresh();
                if (wrapped) menu.SelectList(dir > 0 ? 0 : SlotCount - 1, false, 0);
                else menu.SelectByIndex(menu.CurrentIndex, false);
                if (GameController.Instance != null && GameController.Instance.SFX != null)
                {
                    GameController.Instance.SFX.PlaySFX(GameController.Instance.SFX.SFXMenuNavigate);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[inicial] Erro ao rolar a fila: " + e);
            }
        }

        /// <summary>Posicao 1-based do monstro do item na lista completa, ou -1.</summary>
        public static int PositionOf(MenuListItem item)
        {
            for (int k = 0; k < slots.Count; k++)
            {
                if (slots[k].Button != null && slots[k].Button.MenuItem == item) return offset + k + 1;
            }
            return -1;
        }

        public static void FadeOut()
        {
            foreach (var s in slots)
            {
                try
                {
                    ColorTween.StartTween(s.SpriteGO, GameDefines.Gray, GameDefines.GrayZeroA, 1f);
                    foreach (var ps in s.SpriteGO.GetComponentsInChildren<ParticleSystem>()) ps.Stop();
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("[inicial] Falha no fade de um slot: " + e.Message);
                }
            }
        }

        /// <summary>
        /// Substitui o OnFamiliarButtonHovered do jogo. O original so escreve as linhas de elemento que usa,
        /// nunca apaga as do monstro anterior (os 4 espectrais sempre tem 2 elementos, entao la nunca aparecia)
        /// e estoura o indice se o monstro tiver mais elementos que linhas no painel.
        /// </summary>
        public static void ShowInfo(KeepersIntro k, MenuListItem menuItem)
        {
            var prefab = menuItem.GetComponent<SelectFamiliarButton>().FamiliarPrefab;
            var monster = prefab.GetComponent<Monster>();
            k.FamiliarName.text = monster.GetName();
            k.FamiliarBaseStats.DisplayBaseStats(monster);

            var elements = CollectElements(monster);

            EnsureElementRows(k, elements.Count);
            int rows = Mathf.Min(k.ElementSprites.Count, k.ElementNames.Count);
            for (int i = 0; i < rows; i++)
            {
                bool show = i < elements.Count;
                k.ElementSprites[i].gameObject.SetActive(show);
                k.ElementNames[i].gameObject.SetActive(show);
                if (!show) continue;
                k.ElementSprites[i].SetSprite(GameDefines.GetElementIconString(elements[i]));
                var tm = k.ElementNames[i];
                tm.text = GameDefines.GetElementAsString(elements[i]);
                // reconstroi a malha do texto do zero (o caminho de atualizacao incremental do tk2d
                // deixa lixo/texto velho quando o novo texto difere do que a malha tinha ao ser criada)
                tm.Init(true);
                tm.Commit();
            }
        }

        private static void EnsureElementRows(KeepersIntro k, int needed)
        {
            // No painel do jogo o texto de cada linha e FILHO do icone (todas as linhas de texto tem a mesma
            // posicao local). Clonar o icone ja traz o texto junto; clonar o texto separado o deixava em cima da
            // linha anterior e o texto filho do icone clonado ficava solto, com texto velho.
            bool nested = k.ElementSprites.Count > 0 && k.ElementNames.Count > 0
                && k.ElementNames[0].transform.IsChildOf(k.ElementSprites[0].transform);
            if (nested)
            {
                while (k.ElementSprites.Count < needed)
                {
                    CloneNextRow(k.ElementSprites);
                    var clone = k.ElementSprites[k.ElementSprites.Count - 1];
                    var tm = clone.GetComponentInChildren<tk2dTextMesh>(true);
                    if (tm == null)
                    {
                        Plugin.Log.LogWarning("[inicial] Linha de elemento clonada sem texto filho.");
                        break;
                    }
                    k.ElementNames.Add(tm);
                }
                return;
            }
            while (k.ElementSprites.Count < needed || k.ElementNames.Count < needed)
            {
                if (k.ElementSprites.Count < needed) CloneNextRow(k.ElementSprites);
                if (k.ElementNames.Count < needed) CloneNextRow(k.ElementNames);
            }
        }

        private static void CloneNextRow<T>(List<T> list) where T : Component
        {
            var last = list[list.Count - 1];
            Vector3 step = list.Count >= 2
                ? list[list.Count - 1].transform.localPosition - list[list.Count - 2].transform.localPosition
                : new Vector3(0f, -16f, 0f);
            var go = UnityEngine.Object.Instantiate(last.gameObject, last.transform.parent, false);
            go.name = last.gameObject.name + "_extra" + list.Count;
            go.transform.localPosition = last.transform.localPosition + step;
            list.Add(go.GetComponent<T>());
        }

        /// <summary>
        /// Elementos dos ataques do monstro: habilidades base + arvore de habilidades (onde ficam os ataques
        /// elementais da maioria dos monstros). Espectrais mantem o comportamento original (so habilidades base).
        /// Existem so 4 elementos de ataque: fogo, agua, vento e terra.
        /// </summary>
        private static bool sawNeutral;

        private static List<EElement> CollectElements(Monster monster)
        {
            var result = new List<EElement>();
            sawNeutral = false;
            var sm = monster.GetComponent<SkillManager>();
            if (sm == null) return result;
            if (sm.BaseSkills != null)
            {
                foreach (var go in sm.BaseSkills) AddElements(go, result);
            }
            if (!monster.IsSpectralFamiliar)
            {
                foreach (var tree in sm.GetComponents<SkillTree>())
                {
                    AddTier(tree.Tier1Skills, result);
                    AddTier(tree.Tier2Skills, result);
                    AddTier(tree.Tier3Skills, result);
                    AddTier(tree.Tier4Skills, result);
                    AddTier(tree.Tier5Skills, result);
                }
            }
            // Monstro so com ataques neutros (nenhum fogo/agua/vento/terra): mostra o icone Neutro do jogo.
            if (result.Count == 0 && sawNeutral) result.Add(EElement.Neutral);
            return result;
        }

        private static void AddTier(List<GameObject> tier, List<EElement> result)
        {
            if (tier == null) return;
            foreach (var go in tier) AddElements(go, result);
        }

        private static void AddElements(GameObject go, List<EElement> result)
        {
            if (go == null) return;
            foreach (var dmg in go.GetComponents<ActionDamage>())
            {
                EElement e = dmg.Element;
                if (e == EElement.Neutral) sawNeutral = true;
                bool real = e == EElement.Fire || e == EElement.Water || e == EElement.Wind || e == EElement.Earth;
                if (real && !result.Contains(e)) result.Add(e);
            }
        }

        /// <summary>
        /// Centro e tamanho da caixa do seletor de um slot, calculados a partir do sprite do monstro
        /// (independe de onde fica a ancora do sprite). Usado pelos patches de MenuListItem.
        /// </summary>
        public static bool TryGetBox(MenuListItem item, out Vector3 center, out Vector2 size)
        {
            center = Vector3.zero;
            size = Vector2.zero;
            if (slots.Count == 0 || item == null) return false;
            foreach (var s in slots)
            {
                if (s.Button == null || s.Button.MenuItem != item) continue;
                if (s.Sprite == null || s.SpriteGO == null) return false;
                Bounds b = s.Sprite.GetUntrimmedBounds();
                Transform t = s.SpriteGO.transform;
                center = t.TransformPoint(b.center);
                size = new Vector2(b.size.x * Mathf.Abs(t.lossyScale.x), b.size.y * Mathf.Abs(t.lossyScale.y));
                return true;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(KeepersIntro), "Start")]
    internal static class Patch_KeepersIntro_Start
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.High)]
        private static void Postfix(KeepersIntro __instance)
        {
            try { StarterQueue.Build(__instance); }
            catch (Exception e) { Plugin.Log.LogError("[inicial] Erro ao montar a fila: " + e); }
        }
    }

    [HarmonyPatch(typeof(KeepersIntro), nameof(KeepersIntro.OnFamiliarButtonHovered))]
    internal static class Patch_KeepersIntro_Hovered
    {
        [HarmonyPrefix]
        private static bool Prefix(KeepersIntro __instance, MenuListItem menuItem)
        {
            if (!StarterQueue.Active || menuItem == null) return true;
            try
            {
                StarterQueue.ShowInfo(__instance, menuItem);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[inicial] Erro no painel de informacoes: " + e);
                return true; // cai no comportamento original
            }
        }
    }

    [HarmonyPatch(typeof(KeepersIntro), nameof(KeepersIntro.ConfirmSelectFamiliar))]
    internal static class Patch_KeepersIntro_Confirm
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            if (StarterQueue.Active) StarterQueue.FadeOut();
        }
    }

    // O seletor (colchetes brancos) do jogo se centraliza num objeto invisivel do botao, na base do monstro.
    // Para os slots da fila, usamos o centro e o tamanho do proprio sprite.
    [HarmonyPatch(typeof(MenuListItem), nameof(MenuListItem.GetTargetPosition))]
    internal static class Patch_MenuListItem_Target
    {
        [HarmonyPrefix]
        private static bool Prefix(MenuListItem __instance, ref Vector3 __result)
        {
            Vector3 c; Vector2 s;
            if (StarterQueue.TryGetBox(__instance, out c, out s))
            {
                __result = c;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(MenuListItem), nameof(MenuListItem.GetBoundingSize))]
    internal static class Patch_MenuListItem_Size
    {
        [HarmonyPrefix]
        private static bool Prefix(MenuListItem __instance, ref Vector2 __result)
        {
            Vector3 c; Vector2 s;
            if (StarterQueue.TryGetBox(__instance, out c, out s))
            {
                __result = s;
                return false;
            }
            return true;
        }
    }
}
