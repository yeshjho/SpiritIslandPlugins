using System;
using System.Collections;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using Handelabra;
using Handelabra.SpiritIsland.View;
using HarmonyLib;
using UnityEngine;

namespace YeshjhoMainMenuAnimationSkipPlugin
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        internal static new ManualLogSource Logger;

        private void Awake()
        {
            Logger = base.Logger;
            Logger.LogInfo($"Plugin {MyPluginInfo.PLUGIN_GUID} is loaded!");
            new Harmony("me.yeshjho.mainmenuanimationskip").PatchAll();
        }
    }

    [HarmonyPatch(typeof(MainMenuViewController), "Start")]
    public class MainMenuViewControllerStartPatch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            AccessTools.StaticFieldRefAccess<bool>(typeof(MainMenuViewController), "StartupAnimationHasBeenShown") = true;
        }
    }

    /// <summary>
    /// 뉴스는 인터넷에서 받아 오기 때문에 메인 메뉴가 뜨고 몇 초 뒤에야 도착한다. 원래는 그동안 시작 애니메이션이 나와서 티가 안 나지만,
    /// 애니메이션을 건너뛰면 뉴스가 오기 전에 뉴스 칸부터 나와서 비어 보인다. 그래서 뉴스가 그림까지 다 도착한 다음에 칸이 나오게 한다.
    /// </summary>
    [HarmonyPatch(typeof(NewsPanel), "RefreshNews")]
    public class NewsPanelRefreshNewsPatch
    {
        // 인터넷이 안 되거나 해서 뉴스가 안 오면, 이만큼 기다렸다가 그냥 칸을 내보낸다
        private const float MaxWaitSeconds = 10f;

        // 메인 메뉴는 이 값이 true가 되면 뉴스 칸을 화면 안으로 밀어 넣는다
        private static readonly MethodInfo LoadedSetter = AccessTools.PropertySetter(typeof(NewsPanel), nameof(NewsPanel.Loaded));

        [HarmonyPostfix]
        public static void Postfix(NewsPanel __instance, ref IEnumerator __result)
        {
            __result = RefreshNews(__instance, __result);
        }

        private static IEnumerator RefreshNews(NewsPanel panel, IEnumerator original)
        {
            // 보여 줄 뉴스가 이미 있으면 (다른 메뉴에 갔다가 돌아왔을 때) 원래대로 바로 나온다
            bool hold = NewsHelper.DisplayNewsItem == null;
            Action release = () =>
            {
                hold = false;
                SetLoaded(panel, true);
            };
            if (hold)
            {
                panel.StartCoroutine(Later(MaxWaitSeconds, release));
            }

            while (original.MoveNext())
            {
                if (hold && panel.Loaded)
                {
                    SetLoaded(panel, false);
                }
                // 게임은 뉴스가 왔는지 1초에 한 번만 확인한다. 매 프레임 확인해서 오자마자 나오게 한다
                yield return original.Current is WaitForSeconds ? null : original.Current;
            }
            release();
        }

        private static IEnumerator Later(float seconds, Action action)
        {
            yield return new WaitForSeconds(seconds);
            action();
        }

        private static void SetLoaded(NewsPanel panel, bool loaded)
        {
            LoadedSetter.Invoke(panel, new object[] { loaded });
        }
    }
}
