using System.Collections.Generic;

namespace SurvivalLog.CabinetEverywhere;

/// <summary>
/// 柜子判定两道门（2026-12-24，纯托管零游戏依赖，可独立构建——BasketAid/RailSortMath 同款；游戏侧读数在 CabinetCatalog）。
/// 病灶：旧规则「带包即柜子 − 手工黑名单」，游戏每加一种功能家具（新包 ID）就被当柜子加宽 12 列，出了事再补名单
/// （2026-12-16 食槽 5023/5024/5026 → 2026-12-18 超大型食槽 5031/5032 复发，作者实报超大型禽舍界面超出屏幕）。
/// ① 官方储物包标记 Config_Bag.UseOwnerName：官方 ConfigManager.BuildTaggableFurnitureIds（反汇编实证）即以
///    「带包且包标记=1」生成可打标签储物家具名单——储物柜包全为 1，食槽/待交/电器/宠物/后备箱等功能包全为 0。
/// ② 官方功能组件：Furniture.Initialize 按功能族逐个条件挂载专属组件（调酒台=BartendComponent、酿酒桶=BrewComponent、
///    垃圾桶=TrashCanComponent…），兜「包标记=1 但带专属功能」的多功能储物。
/// 未登记组件（两组名单之外=游戏更新新增）先看家具按钮（StorageFuncIds）：纯储物按钮的家具上是通用组件，放行并
/// 由调用方报警——新增的通用组件若被当成功能组件，会把全部柜子误伤出局；带功能按钮的才是功能家具，直接出局。
/// 两道门管不到的只剩「包标记=1、无组件或只有未登记组件、按钮又全是储物类」的纯配置功能家具（堆肥箱/床/
/// 工作台族/军用物资箱/场景箱子），仍靠 cfg ExcludeBagIds / 代码 NonStorageBagIds 名单。
/// </summary>
internal static class StorageGate
{
    /// <summary>① 包是否官方储物包。useOwnerName=包表 UseOwnerName 值，null=包表/包行取不到（按储物，维持旧行为）；
    /// rackExempt=材料架专属包（官方标记 0，本 mod 按专属容器 kind 'r' 收录，显式放行）。</summary>
    internal static bool IsStorageBag(int? useOwnerName, bool rackExempt) => rackExempt || useOwnerName != 0;

    /// <summary>普通柜子会有的组件：官方 BaseAgent.Initialize / Furniture.Initialize 对家具无条件或按储物属性挂载的全部种类
    /// （Bag=带包、BagState=ShowStorage&gt;0、RatVisit=带包、Durability=有耐久、Tag=可打标签，其余无条件）。
    /// 全游戏检索实证：家具身上的组件只可能是本组 + FunctionalCompNames + 材料架，共 32 种。</summary>
    private static readonly HashSet<string> StorageCompNames = new()
    {
        "BagComponent", "TransformComponent", "FsmComponent", "BagStateComponent", "RatVisitComponent",
        "SlotComponent", "BuffComponent", "FurnitureFuncCDComponent", "FurnitureDurabilityComponent", "FurnitureTagComponent",
    };

    /// <summary>官方功能族专属组件（Furniture.Initialize / InitRobotDock 挂载；材料架另走 kind 'r'，见 RackCompName）。</summary>
    private static readonly HashSet<string> FunctionalCompNames = new()
    {
        "AquariumComponent", "BartendComponent", "BrewComponent", "BuildShopComponent", "CompressorComponent", "CookingComponent",
        "DroneHubComponent", "DroneTripComponent", "DyeComponent", "FeedMillComponent", "GeneratorFuelComponent",
        "HusbandryComponent", "MusicPlayerComponent", "PlantComponent", "RatCageComponent", "RobotDockComponent",
        "ShopComponent", "ShredderComponent", "SignalStationComponent", "TowerDeviceComponent", "TrashCanComponent", "VaseComponent",
    };

    internal const string RackCompName = "MaterialRackComponent";

    /// <summary>储物类按钮（Config_FurnitureFunc）：真柜子/冰箱/车辆存放处身上只会出现这些——取用/整理物资/清点物资/
    /// 取出物资/搜寻/消毒/垫纸片码货/商店购买/做冰块/开关电器/取用物品/搜索衣柜/食物仓/整理后备箱/撬开·解锁·翻找·查看/纸箱2 无名按钮(248)。
    /// 配置表实证：现役 960 种柜子家具里 758 种只有这些按钮，其余是工作台族/野外摆设/上锁物件的其他按钮。
    /// 用途=遇到未登记组件时的第二依据：按钮全在本组=纯储物家具，未登记组件按通用组件放行；多出本组以外的按钮
    /// （调酒/研磨/染色/酿造这类功能按钮）=功能家具。</summary>
    private static readonly HashSet<int> StorageFuncIds = new()
    {
        1, 5, 215, 1101, 1721, 1726, 2006, 2133, 6, 213, 1722, 1723, 307, 318, 319, 404, 80052, 1650,
        1501, 1502, 1505, 1601, 1602, 1605, 248,
    };

    /// <summary>② 家具是否带功能组件。compNames=实例组件类型名、funcs=该家具 Config_FurnitureFunc 按钮表；
    /// unknown=首个未登记组件名（无=null，调用方据此报警）。已登记功能组件=功能家具；未登记组件（游戏更新新增）
    /// 再看按钮：纯储物按钮的家具上是通用组件→放行，带功能按钮→功能家具。2026-12-17 更新实证：一次新增 3 个功能族
    /// 组件，其中调酒台/饲料研磨机的包官方标记=1，只认已登记名单会漏。</summary>
    internal static bool HasFunctionalComp(IEnumerable<string> compNames, IEnumerable<int> funcs, out string unknown)
    {
        unknown = null;
        if (compNames != null)
            foreach (var n in compNames)
            {
                if (string.IsNullOrEmpty(n) || StorageCompNames.Contains(n) || n == RackCompName) continue;
                if (FunctionalCompNames.Contains(n)) return true;
                unknown ??= n;
            }
        return unknown != null && !IsStorageOnlyFuncs(funcs);
    }

    private static bool IsStorageOnlyFuncs(IEnumerable<int> funcs)
    {
        if (funcs == null) return true;
        foreach (var id in funcs)
            if (!StorageFuncIds.Contains(id)) return false;
        return true;
    }
}
