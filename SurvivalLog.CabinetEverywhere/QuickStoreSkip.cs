using System;
using HarmonyLib;

namespace SurvivalLog.CabinetEverywhere;

/// <summary>
/// 跳过官方「整理冷藏 / 整理材料」按钮的预览计数（2026-11-29 作者定案：按钮不要了）。
/// 链路：Reducer_Web_BackpackUI.RecomputeQuickStore → 3059 → ItemManager.OnQuickStoreQuery，
/// 把整个一键入库方案模拟一遍（背包 12×30 塞满时实机 ≈800ms/次），背包侧每次刷新都跑：
/// 开界面、一键整理、物品变动各冻结一帧。跳过后两个计数恒为 0，官方按钮（件数>0 才显示）
/// 不再出现；mod 自己的「一键入库」不经过这条链，不受影响。
/// </summary>
internal static class QuickStoreSkip
{
    internal static void Install()
    {
        try
        {
            var m = AccessTools.Method(typeof(GameCore.HotUpdate.ReduxUI.Reducer_Web_BackpackUI), "RecomputeQuickStore");
            if (m == null) return;
            new Harmony("com.local.survivallog.cabineteverywhere.quickstoreskip")
                .Patch(m, prefix: new HarmonyMethod(typeof(QuickStoreSkip), nameof(Pre)));
            CabinetEverywherePlugin.Log.LogInfo("[CE.预览跳过] 已挂：官方「整理冷藏/整理材料」按钮停用（预览计算不再运行）");
        }
        catch (Exception e) { CabinetEverywherePlugin.Log.LogWarning("[CE.预览跳过] 未挂（回原行为）: " + e.Message); }
    }

    private static bool Pre() => false;
}
