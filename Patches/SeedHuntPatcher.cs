// SPDX-License-Identifier: BSD-3-Clause
// Copyright (c) 2026 The EchoWeaverAP Authors

using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;
using NodeCanvas.DialogueTrees;
using NodeCanvas.Framework;
using NodeCanvas.Tasks.Conditions;
using System.Collections.Generic;
using NodeCanvas.Tasks.Actions;
using System.Reflection.Emit;

namespace EchoWeaverAP.Patches;

/// <summary>
/// Harmony patches to enable the Seed Hunt goal.
/// </summary>
public class SeedHuntPatcher
{
    private const int SeedHuntStartId = 997;

    /// <summary>
    /// HUD element showing number of collected seeds.
    /// </summary>
    private class HUDSeedHuntUI : EchoHudUI
    {
        internal int Goal;
        internal TMP_Text? Text
        {
            get; set
            {
                field = value;
                OnItemAdded(KeyItem.FracturedMemory, PlayerData.GetKeyItemCount(KeyItem.FracturedMemory));
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            PlayerData.OnItemAdded += OnItemAdded;
            OnItemAdded(KeyItem.FracturedMemory, PlayerData.GetKeyItemCount(KeyItem.FracturedMemory));
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            PlayerData.OnItemAdded -= OnItemAdded;
        }

        private void OnItemAdded(KeyItem keyItem, int count)
        {
            if (keyItem == KeyItem.FracturedMemory)
            {
                Text?.text = $"{count} / {Goal}";
            }
        }
    }

    /// <summary>
    /// Extends the HUDManager to load the seed hunt UI.
    /// </summary>
    [HarmonyPatch(typeof(HUDManager))]
    [HarmonyPatch("Start")]
    public static class HUDManager_Start_Patch
    {
        static void Postfix()
        {
            if (Plugin.Randomizer == null) return;
            if (Plugin.Randomizer.Initialized)
            {
                Initialize();
            }
            else
            {
                Plugin.Randomizer.OnInitialized += Initialize;
            }
        }

        private static void Initialize()
        {
            Plugin.Randomizer!.OnInitialized -= Initialize;

            int goal = Plugin.Randomizer.SeedHuntGoal;
            if (goal <= 0) return;

            GameObject layoutObj = new("Seed Hunt HUD", typeof(UnityEngine.CanvasGroup), typeof(ContentSizeFitter), typeof(HorizontalLayoutGroup));
            layoutObj.transform.SetParent(HUDManager.Instance.transform, false);
            // Putting the object in the middle of its siblings ensures it's rendered after the vignette and before screen tint. 
            layoutObj.transform.SetSiblingIndex(HUDManager.Instance.transform.childCount / 2);
            var fitter = layoutObj.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var rectTransform = layoutObj.GetComponent<RectTransform>();
            rectTransform.anchorMin = rectTransform.anchorMax = rectTransform.pivot = new Vector2(1f, 1f);
            rectTransform.anchoredPosition = new Vector2(-150f, -65f);

            var layoutGroup = layoutObj.GetComponent<HorizontalLayoutGroup>();
            layoutGroup.spacing = 15f;
            layoutGroup.childAlignment = TextAnchor.MiddleRight;
            layoutGroup.childForceExpandHeight = false;

            GameObject textObj = new("text", typeof(TextMeshProUGUI));
            textObj.transform.SetParent(layoutObj.transform, false);
            var text = textObj.GetComponent<TextMeshProUGUI>();
            text.font = Resources.FindObjectsOfTypeAll<TMP_FontAsset>().First(f => f.name == "IBM_3270-Regular SDF");
            text.fontSize = 50f;

            GameObject spriteObj = new("sprite", typeof(Image), typeof(LayoutElement));
            spriteObj.transform.SetParent(layoutObj.transform, false);
            var image = spriteObj.GetComponent<Image>();
            image.sprite = Resources.FindObjectsOfTypeAll<SpriteAtlas>()
                .First(a => a.name == "Biome Common Atlas")
                .GetSprite("Ivo_Seed");
            var layoutElement = spriteObj.GetComponent<LayoutElement>();
            layoutElement.preferredHeight = 58f;
            layoutElement.preferredWidth = 70f;

            var seedHuntUI = layoutObj.AddComponent<HUDSeedHuntUI>();
            seedHuntUI.Goal = goal;
            seedHuntUI.Text = text;
        }
    }

    /// <summary>
    /// Switches the Ivo dialogue when the goal has been reached.
    /// </summary>
    [HarmonyPatch(typeof(DialogueStarter))]
    [HarmonyPatch("onInteract")]
    public static class DialogueStarter_onInteract_Patch
    {
        private static bool s_allowedToLeave = true;

        static void Prefix(DialogueStarter __instance)
        {
            int goal = Plugin.Randomizer?.SeedHuntGoal ?? 0;
            if (goal <= 0 || __instance.NPC is not IvoNPC) return;

            if (PlayerData.GetKeyItemCount(KeyItem.FracturedMemory) >= goal)
            {
                __instance.SetStartID(SeedHuntStartId);
                s_allowedToLeave = false;
            }
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codeMatcher = new CodeMatcher(instructions);
            codeMatcher.MatchForward(false,
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(DialogueStarter), nameof(DialogueStarter.StartDialogue), [])))
                .ThrowIfInvalid("Failed to find this.StartDialogue()")
                .SetAndAdvance(OpCodes.Ldsfld, AccessTools.Field(typeof(DialogueStarter_onInteract_Patch), nameof(s_allowedToLeave)))
                .InsertAndAdvance(CodeInstruction.Call(typeof(DialogueStarter), nameof(DialogueStarter.StartDialogue), [typeof(bool)]));
            return codeMatcher.Instructions();
        }
    }

    [HarmonyPatch(typeof(NPC))]
    [HarmonyPatch("Start")]
    public static class NPC_Start_Patch
    {
        private const string FinalNodeName = "SeedHuntFinal";

        private static readonly AccessTools.FieldRef<DialogueStarter, DialogueTree> s_dialogueTreeRef =
            AccessTools.FieldRefAccess<DialogueStarter, DialogueTree>("dialogueTree");
        private static readonly AccessTools.FieldRef<MultipleConditionNode, List<ConditionTask?>> s_conditionsRef =
            AccessTools.FieldRefAccess<MultipleConditionNode, List<ConditionTask?>>("conditions");
        private static readonly AccessTools.FieldRef<CheckScheduleTime, CheckScheduleTime.CheckType> s_typeRef =
            AccessTools.FieldRefAccess<CheckScheduleTime, CheckScheduleTime.CheckType>("type");
        private static readonly AccessTools.FieldRef<CheckScheduleTime, ScheduleTime> s_timeRef =
            AccessTools.FieldRefAccess<CheckScheduleTime, ScheduleTime>("time");
        private static readonly AccessTools.FieldRef<space.Say, List<space.SayInfo>> s_sayInfosRef =
            AccessTools.FieldRefAccess<space.Say, List<space.SayInfo>>("sayInfos");
        private static readonly AccessTools.FieldRef<GameManagerAction, string> s_methodNameRef =
            AccessTools.FieldRefAccess<GameManagerAction, string>("methodName");
        private static readonly AccessTools.FieldRef<AnimateCharacterAction, BBParameter<Transform>> s_characterRef =
            AccessTools.FieldRefAccess<AnimateCharacterAction, BBParameter<Transform>>("character");
        private static readonly AccessTools.FieldRef<AnimateCharacterAction, string> s_animationRef =
            AccessTools.FieldRefAccess<AnimateCharacterAction, string>("animation");
        private static readonly AccessTools.FieldRef<AnimateCharacterAction, bool> s_loopRef =
            AccessTools.FieldRefAccess<AnimateCharacterAction, bool>("loop");

        static void Postfix(NPC __instance)
        {
            if (Plugin.Randomizer?.SeedHuntGoal > 0 && __instance is IvoNPC)
            {
                var graph = s_dialogueTreeRef(__instance.DialogueStarter);
                // The same Graph object may be reused across multiple IvoNPC instances.
                if (graph.allNodes[^1].name != FinalNodeName)
                {
                    AddSeedHuntDialogue(graph);
                }
            }
        }

        private static void AddSeedHuntDialogue(Graph graph)
        {
            var root = (MultipleConditionNode)graph.allNodes[0];

            var seedHuntRoot = (MultipleConditionNode)Node.Create(graph, typeof(MultipleConditionNode), Vector2.zero);
            graph.allNodes.Add(seedHuntRoot);
            Connection.Create(root, seedHuntRoot);
            var checkInt = Task.Create<CheckInt>(graph);
            checkInt.valueA = new() { name = "Global/startID" };
            checkInt.checkType = ParadoxNotion.CompareMethod.EqualTo;
            checkInt.valueB = SeedHuntStartId;
            s_conditionsRef(root)[^1] = checkInt;

            var godlike = CreateActionNode(graph, [
                CreateSayAction(graph, [
                    new space.SayInfo { Statement = { textID = $"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_4_1" } },
                    new space.SayInfo { Statement = { textID = $"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_4_2" } },
                ]),
                CreateAnimateAction(graph, "Speakers/Intermind", "Stunned", loop: true),
                CreateSayAction(graph, [
                    new space.SayInfo { Statement = { textID = $"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_4_3" } },
                ]),
            ]);
            Connection.Create(seedHuntRoot, godlike);
            var conditionList = Task.Create<ConditionList>(graph);
            conditionList.conditions = [
                CreateCheckScheduleTime(graph, new ScheduleTime { Minutes = 8 }),
                CreateIvoStageGeq(graph, 4),
            ];
            s_conditionsRef(seedHuntRoot)[^1] = conditionList;

            var grumpy = CreateActionNode(graph, [
                CreateSayAction(graph, [new space.SayInfo { Statement = { textID = $"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_3_1" } }]),
                Task.Create<HideDialogueAction>(graph),
                CreateAnimateAction(graph, "Speakers/Ivo", "grump-bah"),
            ]);
            Connection.Create(seedHuntRoot, grumpy);
            conditionList = Task.Create<ConditionList>(graph);
            conditionList.conditions = [
                CreateCheckScheduleTime(graph, new ScheduleTime { Minutes = 6 }),
                CreateIvoStageGeq(graph, 3),
            ];
            s_conditionsRef(seedHuntRoot)[^1] = conditionList;

            var smart = CreateActionNode(graph, [
                CreateSayAction(graph, [
                    new space.SayInfo { Statement = { textID = $"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_2_1" } },
                    new space.SayInfo { Statement = { textID = $"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_2_2" } },
                ]),
            ]);
            Connection.Create(seedHuntRoot, smart);
            conditionList = Task.Create<ConditionList>(graph);
            conditionList.conditions = [
                CreateCheckScheduleTime(graph, new ScheduleTime { Minutes = 4 }),
                CreateIvoStageGeq(graph, 2),
            ];
            s_conditionsRef(seedHuntRoot)[^1] = conditionList;

            var child = CreateActionNode(graph, [
                CreateSayAction(graph, [new space.SayInfo { Statement = { textID = $"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_1_1" } }]),
                Task.Create<HideDialogueAction>(graph),
                CreateAnimateAction(graph, "Speakers/Ivo", "nonverbal-nod"),
                CreateSayAction(graph, [new space.SayInfo { Statement = { textID = $"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_1_2" } }]),
            ]);
            Connection.Create(seedHuntRoot, child);
            conditionList = Task.Create<ConditionList>(graph);
            conditionList.conditions = [
                CreateCheckScheduleTime(graph, new ScheduleTime { Minutes = 2 }),
                CreateIvoStageGeq(graph, 1),
            ];
            s_conditionsRef(seedHuntRoot)[^1] = conditionList;

            // 71 - nonverbal-nod
            // 81 grump-enough
            // 82 grump-bah
            // 144 nonverbal-point-multiple
            // 145 nonverbal-nod-point

            var nonverbal = CreateActionNode(graph, [
                CreateAnimateAction(graph, "Speakers/Ivo", "nonverbal-point-multiple"),
                CreateSayAction(graph, [new space.SayInfo { Statement = { textID = $"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_0_1" } }]),
                Task.Create<HideDialogueAction>(graph),
                CreateAnimateAction(graph, "Speakers/Ivo", "nonverbal-nod"),
            ]);
            Connection.Create(seedHuntRoot, nonverbal);

            var final = CreateActionNode(graph, [
                Task.Create<HideDialogueAction>(graph),
                Task.Create<SetGoalAchievedAction>(graph),
                Task.Create<FadeToBlackAction>(graph),
                CreateWaitAction(graph, 4f),
                CreateGameManagerAction(graph, nameof(GameManager.PrepForJumpToFinalPreCreditsText)),
                CreateWaitAction(graph, 4f),
                CreateGameManagerAction(graph, nameof(GameManager.JumpToFinalPreCreditsText)),
            ], name: FinalNodeName);
            Connection.Create(godlike, final);
            Connection.Create(grumpy, final);
            Connection.Create(smart, final);
            Connection.Create(child, final);
            Connection.Create(nonverbal, final);
        }

        private static CheckSaveVariableInt CreateIvoStageGeq(Graph graph, BBParameter<int> value)
        {
            var condition = Task.Create<CheckSaveVariableInt>(graph);
            condition.Key = "ivoStage";
            condition.Condition = CheckSaveVariableInt.ConditionType.GreaterThanOrEqual;
            condition.TargetValue = value;
            return condition;
        }

        private static CheckScheduleTime CreateCheckScheduleTime(Graph graph, ScheduleTime time, CheckScheduleTime.CheckType type = CheckScheduleTime.CheckType.GreaterThanEqual)
        {
            var condition = Task.Create<CheckScheduleTime>(graph);
            s_typeRef(condition) = type;
            s_timeRef(condition) = time;
            return condition;
        }

        private static ActionNode CreateActionNode(Graph graph, List<ActionTask> actionTasks, string? name = null)
        {
            var node = (ActionNode)Node.Create(graph, typeof(ActionNode), Vector2.zero);
            graph.allNodes.Add(node);
            if (actionTasks.Count == 1)
            {
                node.action = actionTasks[0];
            }
            else
            {
                var actionList = Task.Create<ActionList>(graph);
                actionList.actions = actionTasks;
                node.action = actionList;
            }
            if (name != null)
            {
                node.name = name;
            }
            return node;
        }

        private static AnimateCharacterAction CreateAnimateAction(Graph graph, string speaker, string animation, bool loop = false)
        {
            var action = Task.Create<AnimateCharacterAction>(graph);
            s_characterRef(action) = new() { name = speaker };
            s_animationRef(action) = animation;
            s_loopRef(action) = loop;
            return action;
        }

        private static space.Say CreateSayAction(Graph graph, List<space.SayInfo> sayInfos)
        {
            var action = Task.Create<space.Say>(graph);
            s_sayInfosRef(action) = sayInfos;
            return action;
        }

        private static Wait CreateWaitAction(Graph graph, BBParameter<float> waitTime)
        {
            var action = Task.Create<Wait>(graph);
            action.waitTime = waitTime;
            return action;
        }

        private static GameManagerAction CreateGameManagerAction(Graph graph, string methodName)
        {
            var action = Task.Create<GameManagerAction>(graph);
            s_methodNameRef(action) = methodName;
            return action;
        }

        private class FadeToBlackAction : ActionTask
        {
            protected override void OnExecute()
            {
                geode.BScreenFade.StartFadeToBlack(3f, false, _useRealTime: false);
                EndAction();
            }
        }

        private class SetGoalAchievedAction : ActionTask
        {
            protected override void OnExecute()
            {
                Plugin.Randomizer?.SetGoalAchieved(Randomizer.Goal.SeedHunt);
                EndAction();
            }

            protected override string info => "Invoke Randomizer.SetGoalAchieved(SeedHunt)";
        }
    }

    /// <summary>
    /// Adds localized strings for Seed Hunt.
    /// </summary>
    [HarmonyPatch(typeof(GameCopy))]
    [HarmonyPatch("loadCopyForLanguage")]
    public static class GameCopy_loadCopyForLanguage_Patch
    {
        static void Postfix(Dictionary<string, (string copy, string speaker, string agent)> _mapping)
        {
            if (Plugin.Randomizer == null) return;

            _mapping[$"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_0_1"] = ("Give. Seeds.", "Ivo", "Ivo");
            _mapping[$"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_1_1"] = ("So many seeds! For me?", "Ivo", "Ivo");
            _mapping[$"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_1_2"] = ("Thank you, weaver. I am very happy!", "Ivo", "Ivo");
            _mapping[$"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_2_1"] = ("Ah, you found my seeds. I hope it wasn't too much trouble.", "Ivo", "Ivo");
            _mapping[$"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_2_2"] = ("Thank you for taking the time, weaver.", "Ivo", "Ivo");
            _mapping[$"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_3_1"] = ("Took you long enough! How hard is it to find a few seeds?", "Ivo", "Ivo");
            _mapping[$"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_4_1"] = ("You come bearing the seeds. It is greatly appreciated.", "Ivo", "Ivo");
            _mapping[$"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_4_2"] = ("Such a bountiful harvest. Dried and pressed and mixed with a pinch of salt, these make a delectable vinaigrette.", "Ivo", "Ivo");
            _mapping[$"{MyPluginInfo.PLUGIN_NAME.ToUpper()}_SEEDHUNT_IVO_4_3"] = ("All that for a salad?!", "Narrator", "Narrator");
        }
    }
}
