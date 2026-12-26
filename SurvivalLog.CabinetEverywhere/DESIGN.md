# 储藏柜直达 + 标签筛选/场景视图 CabinetEverywhere — 设计文档

> 本文档随源码存放在 mod 自己的文件夹内；**每次迭代改动必须同步更新本文档**
> （文档维护规则见 `docs\00-目录说明.md`）。
> 版本：跟随套件 version.json；机制与实证结论长期有效。
> 验证于 gamekb：`2026-10-23_26157732`（游戏 buildid 26157732 / RuntimeAssets 1.1.19611，实机全绿）
> 2026-10-17 合并重写：原独立 mod `SurvivalLog.CabinetTagFilter` 并回本 mod，其设计文档
> （DESIGN-TagFilter-Archive.md）全部技术取证与演进史保留在**附录 C**，原文件已删除。

## 1. 功能定位

让普通储物类家具（储物柜/橱柜/金属柜/收纳架/保险箱等）出现在制作类界面的容器页签里，
并按界面场景自动收窄页签视野（或手动按标签筛选）：

- **直达**：工作台 / 无人机交易 / 无人机站 / 粉碎机 / 温室 = 柜子页签 + **制作自动取料**
  （官方白名单路径）；烹饪 / 老鼠笼 / 酿酒桶 / 颜料桶 = 柜子页签（状态层注入路径）。
- **场景视图**：每个界面可配置固定视图（食物/材料）或浏览器式下拉自由筛选（见下表）。
- **标签筛选**：标签用游戏官方的"柜子标签规则"（背包界面给柜子设置的同一套，机器人按
  标签归置共用）；A/D 步进切页签自动跳过被藏柜子（十七+轮防闪烁/防卡死工程，附录 C）。

不改存档、不改游戏文件，删 dll 即还原。~~发电机加油界面原生没有容器页签系统（只有背包），
不在本 mod 范围~~（2026-11-07 起已覆盖——bagtabs 装配模式，见 §11）。

### 场景视图表（cfg [Scenario]，默认值按 2026-10-17 spec）

| 界面 | 页面 id（实测 iframe id） | 族别 | 默认视图 |
|---|---|---|---|
| 烹饪 | Cooking | bag | Food |
| 老鼠笼 | RatCage | bag | Food |
| 酿酒桶 | BrewPanel | bag | Food |
| 颜料桶 | DyePanel | bag | Food |
| 口粮压制机 | Compressor | cart0 | Food |
| 工作台 | ToolTable | tt | Material |
| 粉碎机 | Shredder | cart | Material |
| 温室工程台 | GreenhouseBuild | cart | Material |
| 饲养升级（鱼池/禽舍/兽笼/鼠箱） | HusbandryUpgrade | cart | Material |
| 无人机交易 | Trade（不是 TradeUI） | trade | Browser |
| 调度机队（无人机站） | DroneHub | bag | Browser |

视图语义（JS `viewAllows`）：

- **Food**：全部冰箱一律显示（无论有无标签）；柜子按食物域命中（任一标签 Dim 1-4）显示；
  材料架必然不中→隐藏。
- **Material**：材料 + 工具标签的柜子显示；材料架显示；**冰箱隐藏；未打标签柜隐藏
  （2026-10-19 作者定版：通信设备等无标签容器混进工作台既无用又放大整表重算成本；
  要看无标签柜切 Browser 选「其他」）**。材料组当前实现 = 材料+工具（不含冰箱、不含
  未标签、不含食物域柜子）。S.matFood 钩子保留（K2 若定"工作台需含食物域"再启用，
  当前无此键，勿在文档/说明里写"已支持"）。
- **Browser**：下拉自由筛选，选项 = 全部柜子 / 其他（未打标签容器）/ 食物（Dim 1-4 汇总）/
  物资维度（Dim 0）逐标签按官方 Order；材料架补"材料"伪标签参与筛选。选中态按界面记忆
  （localStorage `sltf_sel_v3`，键 = iframe 元素 id），重启保持。

固定视图页无任何 UI 注入（无下拉/触发器）；Browser 页注入自绘下拉（§2.5）。
筛选总开关 `[Filter] Enable` 关闭后不注入筛选（场景视图一并失效，页签全部显示）。

## 2. 实现原理

### 2.1 官方"制作材料源"白名单（直达的核心杠杆，2026-10-10 反汇编实证）

- `ToolCabinetConfig.CraftSourceFurnitureIds`：静态 `HashSet<int>`，cctor 硬编码 **{70006 工具柜}**；
  `IsCraftSource(configId)` = 集合命中。
- E8 扫描全部调用方共 5 个：`AE_OpenHandMade.Run`（工作台）、`ItemManager.CollectTradeContainers`
  （无人机交易，经 OnTradeContainerTabsRequest）、`AE_OpenDroneHubPanel.CollectContainers`
  （无人机站，冷链∪白名单）、`AE_OpenShredderPanel.Run`（粉碎机）、`GreenhouseProgress.CollectMaterialSources`（温室）。
- **工作台自动取料链**：`RA_ToolTable_RecipeClick → ApplyFillRecipe → SelectItemsForRecipeLinked
  → GetLinkedOwnersInFillOrder → GetAllLinkedOwnerIds`，后者反汇编实证读 State_Web_ToolTable 的
  **PlayerBagOwnerId(0x30) + DrawerOwnerId(0x88) + CabinetTabs(0x90 列表遍历)**，取完
  `AnnounceTookFromOtherTabs` 提示。→ 柜子进 CabinetTabs 即原生参与自动补料，零额外改动。
- mod 做法：启动后（5s 幂等）向该 HashSet `Add` 柜子家具 ConfigId。interop 静态私有字段直访
  （首访即触发 cctor），不依赖版本敏感地址。

### 2.2 烹饪类界面（内联冷链过滤，不走白名单→状态层注入）

- `AE_OpenCookingPanel.Run` 内联过滤 `IsElectrical && ElectricalType==1 && ColdRate>0`（只认冷链
  电器）；老鼠笼 `AE_OpenRatCagePanel.CollectFridges`、酿酒 `AE_OpenBrewPanel.CollectFridges`、
  颜料桶同款（PollDye，2026-10-17 加入；interop 取证 `WebUI_Dye` / `State_Web_Dye.BagTabs` /
  `Data_Web_Dye_BagTab` 四字段 Index/OwnerId/Name/Locked，类型与烹饪族同构）。
- 切换路径各界面同构且通用：`ApplySwitchBag(ownerId) → State_Extensions_Item.GetBagData(ownerId)`，
  无类型过滤，tab 的 Locked 标志控制解锁。
- mod 做法：**状态层页签注入**——`ReduxUISystem`（BaseSingleton）→ `IsUIActive(Il2CppType)` +
  `GetStateByUI(Type)→State_Web_XXX`（非泛型，绕开 interop 泛型坑）→ 向 `BagTabs`
  （ObservableList）追加 `Data_Web_XXX_BagTab`（构造 R3.ReactiveProperty 填 OwnerId/Name/Locked=false）。
  0.5s 轮询幂等：界面打开期间发现柜子 ownerId 缺页签就补挂（打开/刷新重建后自动恢复）。
  注入后必须 `WebUIVm.MarkAllMsgDirty() + OnMsgChange()` 重推（脏标记制，附录 B §B4）。

### 2.3 柜子名单与统一容器扫描（CabinetCatalog，单遍两名单）

- 配置层：扫 `Config_Furniture_Dict`，默认收录**全部带储物包**的家具（不按 FurnitureType
  分类——实测 Type=0/3 里也有大量真容器），仅排除非储物包 + 冷链电器 + 用户 Include/Exclude。
  家具粒度默认排除（与纸箱/自制工具台共用包，按包排会误伤纸箱，只能按家具 ID）：自制工具台
  313/80033/80164、载具 1024-1028/42033、**染料桶 66196（BagId 1010）、材料堆 330/384/389/9126
  （BagId 2003，仓库管理员专属四个变体）**——后两者 2026-10-17 作者实测日志实锤混进工作台/
  粉碎机的柜子名单（功能容器/角色专属），追加排除。
- 运行时：**单遍直扫 `AgentManager.agentList`**（5s 周期，原直达/筛选两个扫描合一），
  同一次遍历产出两份名单：
  - `AllContainers`——家中全部储物容器（柜/冰箱/材料架 + 标签 TagIds + Kind），**筛选用**；
  - `HomeInstances`——其中柜子子集（kind=='c' 且配置名单命中），**直达注入用**（语义与合并前一致）。
- Kind 三值：'c'=柜子（直达注入子集）/ 'f'=冰箱（冷链电器，走原生冰箱页签）/ 'r'=材料架
  （MaterialRackComponent 存在即材料架，不能打标签只能放材料）。
- 非储物功能包双保险排除（cfg ExcludeBagIds + 代码内 NonStorageBagIds 常量）：功能容器页签
  （如无人机**中控台 BagId 1009**，家具 9080——2026-10-17 作者实测发现 1008 无人机货舱在名单
  而 1009 漏网，被注入烹饪/酿酒等界面，已补；两包同在名单）误收进筛选名单会被当柜子藏掉，
  A/D 切过去即被弹回＝卡死闪一下（2026-10-15 五轮实测，附录 C）。该双名单**只挡页签/筛选
  （AllContainers 收录），不挡柜宽**——柜宽白名单 `[Rail] SizeIncludeBagIds`（十六批，默认
  1009 中控台）包含优先于排除，其格宽照 UniformBagWidth 统一（2026-11-05 作者复测「宽度
  不是 12」拍板）。
- 性能顺序：TryCast → 配置查包/名单（廉价，滤掉 ~90% 家具）→ 主图严格相等短路 → 仅非主图
  走 IsHomeMap（家地图组判定，重）→ 通过者才读类别/标签（组件字典/电器属性最贵，放最后）。
- **工作台抽屉（十八批终案，2026-11-06）**：抽屉=全局包 5010/5012/5013 三档（不挂家具、全工作台
  互通），宽度入 SizeEngine 目标集直写（RailUi.DrawerBagIds）；备料格（1010 家具包）9 配置退场
  页签；抽屉另补进 交易/粉碎机 页签（DrawerTabs.cs 视图层注入）。**十七批的换绑方案已整体退役**
  （误判：把工具台家具的备料包当抽屉——详见 CHANGELOG 十八批）。
- **交易页「回应求助」柜子页签补挂（2026-11-08，TradeTabs.cs v2 + railui.page.js 兜底）**：双根因。
  ①电台回应求助路（OnBtOpenTradeRosterUI）开页建全新 state 后**同帧**发 3049 容器收集请求，
  晚到即丢（对照：官方另一条派送路 SwitchTradeToDispatchAsync 特意等 UI 挂载后才请求）；选人
  只切 phase 无重发 → 该路 Containers 源名单恒空（正常终端交易路时序无竞态=页签齐全；RVA 全录
  TradeTabs.cs 头注）。②页面只消费 BagTabsJson ReactiveProperty（WebBind 直绑 _BagMsg；BagTabs
  列表是 reducer 工作集，改列表页面零感知=列表级写全废，DrawerTabs/TabGate.PollTrade/FixStale-
  TradeSizes 在交易页的列表级写同病）+CERail 替换背包列宿主后 Vue 晚建 .bag-tabs 落**脱文档宿主**
  =doc 查询 miss 页签槽死空（会话首开走求助路则整会话交易页无页签）。修=TradeTabs.Ensure 走
  **官方源名单**：HomeInstances 缺席柜子（View_Trade 谓词+sel 同 TabGate 口径）造 TradeContainerInfo
  进 State.Containers，直调 `Ac_TradeUI_SetContainerTabs.SendAction(合并表)` 让官方 reducer 全链
  自跑（RebuildBagTabs 原生重建列表+json+推送）；FastPoll 开页翻转抢跑+0.5s 轮询+派发节流；
  正常路原生已在=零动作幂等；门=General+EnableCraftSource。rail 侧 ensureTabsInSlot 增 DEADHOST
  （被替换宿主缓存，RACKEL 同款）脱文档取件兜底。
- ~~**工作台抽屉换绑（十七批，2026-11-06，已退役）**~~：抽屉与柜子宽度不齐=切页签缩放变形；抽屉的包 1010
  与染料桶原料槽(66196)/纸箱(307-309)/工具台桌共包，直改即染料桶变形——DrawerWidthEngine
  （RailUi.cs，与 SizeEngine 并列、同 [Rail] Enable 门、同 cfg UniformBagWidth）给自制工具台
  (313/80033/80164)换绑**专用克隆包 99001010**（[w×1010 原高]，1010 一字不动）。三层驱动：
  每帧门（抢在生成波前）+ **Harmony 前缀挂 Furniture.Initialize 全重载**（body 现场读 BagId 前
  幂等换绑=零过渡帧的构造性保证）+ 5s 在场清扫（SetBagConfigId+BagCache 重指，add-if-missing
  不被覆盖）。存档中立（AgentSave 无包 id 字段；x≥6 物品卸载后原版视图不可见=SizeEngine 同类
  已拍板代价）；克隆包入 ModShared 改宽黑名单防兄弟 mod 打架。取证链 spec C1-C9（十六批同源
  反汇编）。**壳宽 uniformWidth 地板**（railui.page.js）：契约 v4 增补 ctx.uniformWidth（bagCap
  同款直推，0=off 停用信号），syncRailWidth 首见 uniformWidth 列自标定本页地板宽 → 壳宽=
  max(跟随宽, 地板)——漏网窄柜两侧留白不缩放、整页零重排；cols=dispModel+DOM 计列兜底
  （gridTemplateColumns——const 实例页 for-in 不可见）。native 页 .grid-container min-width
  同款已随十九批撤除（「+18 内边距」系 rail 机器页几何误植——官方 inline 宽=cols*56 零内边距，
  恒超宽露黑块；native 页各面板独占一袋无切页签缩放场景，地板零收益）。
- Redux 包镜像补全：新摆放家具的包要重读档才进 `State_Data_Item.BagCache`（GetBagData 直接
  索引，缺失即抛→页签点切换静默失败）；每轮为缺失柜子补 `BagCache[owner]=bagConfigId + 空
  OwnerCache`，与读档后状态一致（附录 B §B4 根因 3）。

### 2.4 筛选通道与数据契约 v3（TagFilter + tagfilter.page.js）

- 通道：`WebUILayer.canvasWebViewPrefab.WebView`（Vuplex IWebView）`ExecuteJavaScript` 注入
  引导脚本（内嵌资源 `tagfilter.page.js`，每 5s 幂等重注，WebView 崩溃重建后自动重挂）+ 每周期
  直推标签数据 JSON（体量 ~2KB，免维护注入先后时序）。Root 与 iframe 同源（实测验证成立，
  探针留痕：日志 `同源探针: OK/XORIGIN`）。
- **数据契约 v3**（`window.__SLTF__.setData(json)`）：
  - `owners`：ownerId → `{t:[tagId...], kind:'c'|'f'|'r'}`（v2 为纯数组，读取统一走 `ownerOf`
    兜底旧形状）；家中全部容器含空标签；材料架补"材料"伪标签保留在 t 内。
  - `lib`：标签库（id/order/dim/name + **v3 追加 icon/color 原样字符串透出**，JS 不解析只透传
    给自绘下拉）。Dim 语义（BackpackUI.js 实证）：4=全部食物 / 1=做到哪一步 / 2=什么食物 /
    3=状态 / 0=物资。
  - `scenario`：页面 id → 'food'|'material'|'browser'（cfg [Scenario] 直出，cfg 改动重推即换视图）。
  - `railOn`（v3 增补段，T13）：[Rail] Enable 直出——rail 覆盖页旧筛选行为让位门，消费与
    回退语义见 §9.6。
- **记忆 v3**：`localStorage.sltf_sel_v3` = `{页面id: 选择}`，按界面独立记忆（v2 全局单值废弃、
  不迁移）；选择 = 标签 id 数字 | 'other' | 0（全部柜子）。
- JS 侧行为全貌（截读消息/隐藏 DOM/**扣发+伪造切换**/回声丢弃/冻结/自绘下拉）见附录 C
  （原 TagFilter 设计文档实录，含十七+轮防闪烁演进）；**当前不再是"只隐藏 DOM 不发事件"**——
  A/D 步进到被藏柜子时 JS 会以页面同款事件伪造切换（官方链，见附录 C 演进七轮起）。

### 2.5 自绘下拉（2026-10-17 定稿：BetterTrade 同构——包裹器+行内插入+纯 CSS 锚定+静态样式表）

> 十轮作者实测反馈迭代出的终态。教训链（症状→根因→为什么终态这样设计）：
> 页签行末被挤→改绝对定位；视口角落跑出面板→改列容器锚定；尺寸两页不一致→k 反推；
> 点开列表尺寸跳→样式表被无 k 调用按 kk=1 整表重写（采样实锤 sheet 字体 12.26→7.76）；
> 首帧闪小→按钮未渲染时 k 回退 body zoom=1（交易页缩放在祖先层）；改测一次写死→首帧量错
> 成永久错误；offsetTop 定位→行内坐标恒≈0 误判"放不下"向下开出屏；包裹器被误设 static→
> 弹层失去锚点飘出屏+被 #trade overflow 裁切隐身（CDP 实锤 pop y=-108）。
> **结论：JS 算坐标/运行时算样式这条路整体是错的**（每条换算路径都是新 bug 源）。终态与
> BetterTrade 自身同构：它怎么做我们怎么做，浏览器布局引擎负责一切几何。

- **包裹器（.sltf-dd-wrap）**：按钮外套一个 `position:relative;display:inline-flex` 的 div
  （BetterTrade .bt-view 根同构）——**relative 是弹层的锚定块，行内分支永不许改 static**
  （改 static 弹层即失去锚点，作者实测隐身根因）；无锚行兜底分支用 absolute（同为 positioned，
  弹层锚定同样成立）。Vue 重渲染摘除由 isConnected/ownerDocument 重建分支兜底。
- **触发器落位（placeDD）**：**行内插入**（零坐标计算）——交易页插在 `.sort-btn`（BetterTrade
  自己的稳定锚，它每次重绘 insertBefore 到 sort-btn 紧左边、够不到我们右侧）之后；调度机队插进
  负重条行 `#bagCap`（官方 flex 行实证）最左；锚行必须 flex（守卫），无锚行=col 绝对左下兜底。
  外来 mod 按钮卸载→行自动收拢（"自动居左"免费获得）。旁按钮晚注入的时序由 0.5/1.5/3s 延迟
  重放三轮覆盖。排除自家弹层元素参与锚扫描（弹层选项行在列底带会被误当邻居——"点一下跳位"根因）。
- **样式（ensureDDStyle，静态一次写成永不重写）**：**逐字克隆 BetterTrade 下拉库 CSS**（其 dll
  内嵌 page.js 提取的 .PFX-btn/:hover/.PFX-active/.PFX-menu/.PFX-on，token：fg #fff、accent
  #fbb034、menu-bg #1d1e22）——两页同款（作者核心诉求）。计量值按**静态查表 k**（DD_K_TABLE：
  Trade 0.62/DroneHub 0.845，作者机实测）归一：css=视觉值÷k（视觉值=BT css×DD_VIS 0.647）；
  **按钮/选项行显式 height**（内容撑高在缩放层下有舍入怪癖，回归测试实测差 6.6px，显式高后
  两页 0.0px 差）。样式表带 `__sltfK` 只写一次——**任何路径不再重写**（重写=尺寸跳变之源）；
  页面重载随文档重建。选中某标签→按钮 `.on` 金色激活态（其排序激活同语义）。内联 cssText 只留
  布局（内联外观压死样式表 :hover，复审 R1 旧坑）。
- **弹出层（togglePop）**：挂**包裹器**内，`position:absolute; left:0; bottom:calc(100% + 6px)`
  ——**纯 CSS 锚定零 JS 坐标**（BetterTrade .PFX-menu 同款）；右缘溢出翻转 right:0（rect 只做
  视觉空间比较，无换算）。弹层自身尺寸（min 104/max 150/max-height 190≈10 行+滚动）按表 k 归一。
  选项行 `<button>`+data-interactive；官方图标（TAG_ICONS 同源提取+33 键静态兜底）+官方色
  currentColor+选中 ✓。任意 mousedown（capture）关闭。
- **回归测试（tools/dd_regression_harness.html + dd_regression_test.js，本地 Chromium 无游戏
  依赖）**：仿两页缩放结构（.pa zoom .845/.pb zoom .62）+overflow:hidden 祖先，12 项断言：
  弹层贴身（gap 3-10px）/水平对齐/不出视口/不遮按钮/包裹器 relative/两页按钮视觉等高（≤1.2px）/
  激活不连坐外来按钮。**本控件任何改动必须先过这套**（规则同 docs\00：构建 0 错误+node --check）。

#### 2.5.1 页面双缩放空间（2026-10-17 实证，后续所有 UI 注入任务的硬知识）

- **双空间问题**：rect（getBoundingClientRect）是缩放后**视觉像素**，element.style 写的是缩放前
  **css 布局像素**，同一坐标两空间差 1/缩放系数。**两页缩放挂的层级不同**：调度机队=body 带
  CSS `zoom`（≈0.845，getComputedStyle(body).zoom 测得到）；交易页=祖先层 #app 链缩放（≈0.62、
  body zoom=1）——只读 body zoom 的官方 showFitTip 公式在交易页静默失效。
- **测量路线全部失败**（勿再走）：按钮自比值 k（未渲染时回退 body zoom=1→首帧闪小+祖先层页
  恒错）；列容器比值 k（测一次写死→首帧量错成永久错误）；rect÷k 定位（长距离换算放大表值误差
  →遮盖/飘远/出屏三症状）；offsetTop 定位（行内坐标恒≈0 误判放不下）。**终态两招**：
  ①计量类 css 用**静态查表 k** 生成一次（表值=作者机实测，改分辨率/游戏改版更新 DD_K_TABLE）；
  ②几何锚定用**纯 CSS**（包裹器+bottom:calc()），浏览器布局引擎原生处理缩放，无任何换算路径。
- 规则：凡「rect 读出→写进 style」的换算=潜在 bug 源，优先找 CSS 原生锚定替代；确需换算的
  场景（如右溢出判断）只做 rect↔rect 视觉空间比较。

### 2.6 代码结构

| 文件 | 职责 |
|---|---|
| `CabinetEverywherePlugin.cs` | 入口：配置定义（Access/Filter/Scenario/Debug 四区）、AccessTicker（慢通道 5s：名单重扫+白名单+统一扫描+筛选；快通道 0.5s：页签注入轮询+工作台修剪轮询） |
| `CabinetCatalog.cs` | 统一容器扫描：单遍产出 AllContainers（筛选）+ HomeInstances（直达）+ 包镜像补全 + DumpFurniture 诊断 |
| `CraftSourceInjector.cs` | 白名单注入（幂等 Add + 日志自证）；**对称移除 RemoveAll**（2026-10-24：按 `_added` 集合逐条 Remove 后清空，禁用路径与 EnableCraftSource=false 路径都调；状态迁移写 `BepInEx\CE_gate_trace.txt` 自证） |
| `ToolTablePruner.cs` | 工作台 CabinetTabs 修剪：扫描=所见（2026-10-19/20 制作卡顿治理，见 2.7） |
| `TabInjector.cs` | 烹饪/老鼠笼/酿酒/颜料桶 页签注入（会话防重、缺则补挂、Repush 重推；Repush 供 Pruner 共用） |
| `TagFilter.cs` | WebView 注入通道：幂等引导 + 标签数据 JSON v3 + scenario 段 + 同源探针 |
| `tagfilter.page.js` | 内嵌资源 JS：截读页签数据、DOM 隐藏、消息层扣发+伪造切换、回声丢弃、场景视图判定、自绘下拉 |
| `ModShared\BagTableRw.cs` | 共享源码（ConfigManager/FurnDict/ParseIds/FurnName，编译进本 dll） |

**JS 改动纪律**：`tagfilter.page.js` 是内嵌资源（verbatim 字符串坑根治，node --check 可校验）；
改完必须 `node --check` + 重编 dll + 部署复测（A/D 步进/到头/边界落点/交易页卡死是回归高危区，
见附录 C 演进史）。

### 2.7 工作台页签修剪：扫描=所见（2026-10-19/20 制作卡顿治理，v1.3.8 起默认行为）

**问题链（docs\工作台制作卡顿取证档案_2026-10-19.md G3/G12）**：原生每次重算
（RefreshRecipeList，工作台开着期间制作事件驱动高频触发）按 CabinetTabs **逐容器**取物品
扫描全部配方（成本=Σ容器物品行×配方数）；白名单是类型粒度，表达不了实例标签 → 此前
"全量进列表 + JS 藏显示"，显示收窄了、扫描没收窄，制作批量+3 倍速时高频全量重算=卡顿主放大项。

**做法**（零 Harmony，状态列表操作，TabInjector 同手法）：开台后 0.5s 轮询——
- 首见条目登记全量底（ownerId/config/name/IsRack）；
- 按视图谓词（与 tagfilter.page.js viewAllows **同语义**：Material=材料/工具标签+材料架伪标签，
  Food=食物域 dim1-4，Browser 不剪；ownerId 不在容器表→放行，JS 对 undefined 同款）计算期望集；
- 对账收敛：移出新隐藏（**活动页签不剪**，防原生 activeLeftTab 错位）+ 按登记加回新可见
  （标签变更即时生效），签名不变则零动作零重推；
- 修剪后重排全部 Index=列表位次并平移 ActiveLeftTab（索引语义 JS 实证：activeLeftTab<2=背包/
  抽屉，柜子页签从 +2 起，TAB_SWITCH{j+2}）；动过列表才 `Repush`（MarkAllMsgDirty+OnMsgChange）。

**边界**：背包/工作台抽屉不在 CabinetTabs（原生 GetAllLinkedOwnerIds 另加），永不受影响；
自动取料随列表收窄（所见即所取料范围）；交易/无人机站/粉碎机/温室不受本组件影响（Browser
全量语义 / 它们无高频重算）。原生开台瞬间的一次全量重算仍在（RA_Open 先跑、修剪 0.5s 后到），
卡顿场景是制作期间的高频重算，开台一次性成本与现状相同。

**日志**：汇总行常开（开台登记 N 条 / 修剪 X 加回 Y 扫描集=N）；逐条判定明细走
`Debug.Verbose`（发版关开关即静默，不删代码——2026-10-19/20 作者定版的工作方式）。
修剪为默认行为（v1.3.8 起无独立开关，回滚=降级 dll）。


### 2.8 工作台袋刷新合并：一次做一次算（2026-10-19/20 制作卡顿治理第二步）

**量化依据（ToolTableProbe 实测，维修零件×10）**：重算 53 次/制作期（5.3 次/秒），单次 avg 38.9ms
max 65ms；每件完成 TryCreateItem 230~263ms。级联构成（G4/G14）：单件完成的同帧里 材料移除×N +
产物入包×M 各触发一次全量重算，加 RA_Result 自身+自动级联 ×2 → 每件 5~6 次。

**做法（作者定版设计，否决固定频率阀）**：Harmony prefix 挂 `Ac_ToolTable_RefreshBag.SendAction()`
（无参，袋变更→RA_RefreshBag→RefreshRecipeList 风暴的统一入口）——同帧多次触发只挂待办、
下一帧由 AccessTicker（每帧最先）补派一次；补派走原生完整派发管线（界面自然重推，区别于
已回滚的"计算层跳过"阀）。RA_Result 内部重算不碰（每件保留 1 次）。
**每件完成 = 1+1 = 最多 2 次重算；显示滞后一帧（16~33ms）**；点配方/制作/收产物原路径零影响。
补派期间 _flushing 直通防自环。默认行为（v1.3.8 起无独立开关）。
## 3. 配置项（com.local.survivallog.cabineteverywhere.cfg）

| 分区.键 | 默认 | 说明 |
|---|---|---|
| General.Enabled | true | 总开关（ModCenter 启停位，2026-10-24）：false=白名单注入对称移除（RemoveAll）并全线停写停注入（Ticker 首行门：页签注入/筛选/修剪/袋刷新合并全停，合并 prefix 放行官方刷新）；已开界面重开后收敛（原生重建页签）。下次启动不加载（不创建 Ticker、不装合并补丁，零日志零改写） |
| Access.EnableCraftSource | true | 工作台/无人机交易/站/粉碎机/温室 的页签+自动取料；false=对称移除本会话注入 |
| Access.EnableCooking / EnableRatCage / EnableBrew / EnableDye | true | 烹饪/老鼠笼/酿酒桶/颜料桶 页签注入 |
| Access.IncludeFurnitureIds | 空 | 追加家具 ConfigId（强制加入） |
| Access.ExcludeFurnitureIds | 313,80033,80164,1024-1028,42033,66196,330/384/389/9126 | 排除家具（自制工具台+载具系+染料桶+材料堆：后两者=功能容器/角色专属，与纸箱共用包只能按家具排除） |
| Access.ExcludeBagIds | 电器/机器槽/围栏/吊篮/门窗/床/垃圾桶等 23 项（含无人机货舱 1008/中控台 1009） | 排除整包系（非储物功能包）；只挡页签/筛选，不挡柜宽（见 Rail.SizeIncludeBagIds） |
| Rail.UniformBagWidth | 12 | 柜宽统一（0=off，v1.8.4b SizeEngine）：家中柜子+冰箱的 Config_Bag.Size 宽内存直写为该值（高不变，容量=宽×高随之变；5s 幂等重扫；材料架不动；政策全文=RailUi.cs SizeEngine 头注）。**含工作台抽屉**（十七批 DrawerWidthEngine 换绑克隆包 99001010 跟随本值，1010 共包零触碰）**与壳宽地板**（窄柜两侧留白不缩放；=0 时两者整体停用） |
| Rail.SizeIncludeBagIds | 1009 | 柜宽白名单（十六批）：Access 双名单挡的是页签/筛选语义，不挡宽度——白名单**包含优先于排除**，直进 SizeEngine 目标集（AllContainers 之外的功能包也收，配置级直写；默认=无人机中控台 1009；厨房电器/机器槽等槽位语义包勿加，改宽即变形） |
| Burden.BackpackBurden | 0 | **背包负重上限（公斤，负重批 2026-11-07）**：0=官方原值；0~1000，写表=kg×1000（内部单位=克）。BackpackBagIds 9 包统一，天赋加成照常叠加；读档后对已穿背包生效（见 §13） |
| Burden.CabinetUnburden | true | **柜子负重解放（负重批 2026-11-07，原独立 mod CabinetBurden 并回）**：true=家具储物包 Burden 清零（官方无负重语义，负重条整行隐藏）；false=写回原生。名单自动发现，内置排除购物车 3/轿车 4；读档后对已存在容器生效（见 §13） |
| Filter.Enable | true | 标签筛选总开关：关闭后不注入筛选（场景视图一并失效，页签全部显示） |
| Scenario.View_Cooking / View_RatCage / View_BrewPanel / View_DyePanel / View_Compressor | Food | 烹饪/老鼠笼/酿酒桶/颜料桶/口粮压制机 视图 |
| Scenario.View_ToolTable / View_Shredder / View_GreenhouseBuild / View_HusbandryUpgrade | Material | 工作台/粉碎机/温室工程台/饲养升级 视图（饲养升级通过 `Reducer_Web_HusbandryUpgrade.RA_Open` prefix 预筛 + `TabGate.PollHusbandryUpgrade` 对账） |
| Scenario.View_Trade / View_DroneHub | Browser | 无人机交易/调度机队 视图 |
| Debug.Verbose | false | 每条明细 |
| Debug.ListOnReady | true | 启动日志列全名单（核对用） |
| Debug.DumpFurniture | false | 全量家具明细诊断（owner/map/楼层/判定，热改约 5s 生效） |

视图枚举：Food=食物标签柜+全部冰箱；Material=材料/工具标签柜（不含冰箱与未打标签柜，
2026-10-19 定版）；
Browser=下拉自由筛选。发版打包时 make_mods_release.ps1 会把 Include/ExcludeFurnitureIds 归一
为空、ExcludeBagIds 保留默认、Filter.Enable 归一 true、Scenario.View_* 归一发布默认、
Debug 全关（防本机实验值带进发布包）。

**cfg 首跑固化坑**：BepInEx 不用代码新默认覆盖已生成的 cfg——改默认名单后要同步改用户侧
cfg 文件（置物架排除/炉具排除/电器排除三次演进都靠手工同步）。
**旧独立筛选 mod 用户**：曾装过 `com.local.survivallog.cabinettagfilter.cfg` 且 Enable=false 的，
合并后筛选开关以本 cfg `[Filter] Enable`（默认 true）为准，旧 cfg 随安装器清理（InstallDelete）。

## 4. 与原生 / 其他 mod 的交互

- 与 4 个扩容 mod 零冲突（一个管格子数量，本 mod 管出现在哪些界面/可见性）。
- 温室/粉碎机连带认柜子（白名单 5 消费方共用，无法只开部分界面——属增益）。
- 柜子页签遵守原生规则：无负重语义；保鲜看家具冷链属性（柜子非冷链，食物放柜子不保鲜——原生行为）。
- 筛选是显示层：**除工作台外**不改下发给界面的 tab 数组/下标（索引制界面切错柜子的根因，
  附录 C §C6）；工作台是唯一例外——2.7 修剪直接改 CabinetTabs（改后重排 Index+平移
  ActiveLeftTab+Repush，2026-10-19/20 卡顿治理，扫描=所见）。
  工作台自动取料随列表收窄（所见即取料范围，符合直觉）；其余界面自动取料链不受影响。
- interop 依据：`ToolCabinetConfig.CraftSourceFurnitureIds` 静态属性直访（先例
  ConfigManager._bagSizeSet）；`Il2CppType.From()` 转换 UI 类型参数；`R3.ReactiveProperty<T>`
  构造可 new；`agentComponentDictionary` 按 Type 索引直达组件（无泛型/枚举坑）。

## 5. 已知限制

- 烹饪"一键填装"是否遍历全部页签未逐指令实证（工作台已实锤）；实测以切换到柜子页签再点菜谱为保底用法。
- 家具 Type=0 的场景固定储物物（9120 金属柜/9168 抽屉柜等）默认不含（不可搬运场景摆设）。
- 页签为运行时注入，烹饪类界面每次重开会重建（0.5s 内自动补回，肉眼无感）。
- mod 注入前界面已收到首份 BagMsg 的场景：页签数据要等下一次推送才开始隐藏（轮询周期 5s 内）。
- 标签变更（背包界面改标签）最迟 5s 内同步到筛选。
- Browser 页选中一个没有任何容器匹配的标签时会藏掉全部容器页签（只剩背包）——全量选项语义下的预期行为。
- 同源不成立（探针非 OK）时筛选整体静默失效，需换 C# 状态层方案另议。
- 版本鲁棒性：白名单/状态层路径均不依赖硬编码地址；官方 WebUI 页面 DOM/字段变化会命中
  detectC 兜底"宁可不藏也不错藏"（附录 A 穷举表是对照基线）。

## 6. 演进要点

- v1.1.0（2026-10-10）：直达首发。白名单注入 + 烹饪/老鼠笼/酿酒页签注入；37 条柜族名单（启动日志自证）。
- v1.1.2（2026-10-11）：修复"新柜子不生效"四连根因（附录 B §B4）；名单放宽为全容器默认收录；
  扫描性能优化；DumpFurniture 诊断；排除清单定型。
- v1.3.0（2026-10-14）：标签筛选拆分为独立 mod CabinetTagFilter（本轮已并回，历史见附录 C）。
- 2026-10-17（本次，版本号待作者定）：
  - **合并**：CabinetTagFilter 并回本 mod（双 Ticker 合一、容器扫描合一为 CabinetCatalog 单遍
    两名单、JS 迁内嵌资源 tagfilter.page.js）；安装器移除独立组件、InstallDelete 清理旧
    dll/cfg（发布登记见 CHANGELOG/安装器脚本）。
  - **场景视图**：cfg [Scenario] View_*（10 页）+ 数据契约 v3（owners 对象化/lib 带图标色/
    scenario 段）+ 固定视图判定 viewAllows（food/material/browser）。
  - **记忆 v3**：sltf_sel_v3 按界面独立记忆（iframe id 为键）+「其他」（未打标签容器）选项。
  - **颜料桶**：PollDye 页签注入（颜料桶界面柜子页签，bag 族筛选自动覆盖）。
  - **自绘下拉（终态）**：BetterTrade 同构——包裹器（relative，弹层 CSS 锚点）+ 行内插入
    （交易页 .sort-btn 右侧稳定锚/调度机队负重条行最左）+ 纯 CSS 弹层锚定
    bottom:calc(100%+6px) + 静态样式表（BT 下拉库逐字克隆，k 查表归一+显式高度，一次写成
    永不重写）+ 本地回归测试 12 断言（tools/dd_regression_*，无游戏依赖，改动必过）。
    十轮反馈排障史（症状→根因→教训）见 §2.5 引语与 §2.5.1。
  - **取证工具**：tools/cabinet_views_cdp.js（CDP 只读断言：计数/下拉/记忆三模式）+ K2/K3/K4
    取证操作手册（作者节点）。
  - **白盒穷举**：10 页 × 页签字段/active 字段/切换事件/族别 对照表落附录 A，拦截链覆盖核对闭环。
  - **作者实测反馈修复（fix-wave-2）**：染料桶 66196、材料堆 330/384/389/9126（与纸箱共用包
    只能按家具排除）与无人机中控台 BagId 1009 补进排除名单——cfg 默认值/游戏侧 cfg/
    NonStorageBagIds/本文档四处同步（§2.3、§3）。
  - **触发器/弹层十轮排障（fix-wave-2..9，2026-10-17）**：症状链与各轮根因已沉淀进
    §2.5 引语（跳变=无k调用整表重写、首帧闪小=未渲染回退body zoom、offsetTop 行内坐标
    误判、包裹器 static 失锚隐身等），终态方案与回归测试见 §2.5；双缩放空间硬知识 §2.5.1。
- 2026-10-24（ModCenter 启停门，T11）：
  - **General.Enabled 总开关**：Load 早退（全部 Bind 后、Ticker/合并补丁创建前——停用=
    零 GameObject 零补丁零日志）+ AccessTicker.Tick 首行门（运行中关闭：对称移除白名单后
    全线停写停注入）+ RefreshCoalescer.SendPrefix 首行门（放行官方刷新）+ TagFilter.Tick /
    TabInjector.PollAll 首行门（不再注入筛选 JS/柜子页签）。
  - **白名单对称移除补丁**：CraftSourceInjector 新增 `RemoveAll()`——`_added` 集合逐条从
    `CraftSourceFurnitureIds` Remove 后清空（官方原有 70006 不在集合内永不误删；移除失败
    残留者保留下轮重试）；禁用路径与 `EnableCraftSource=false` 路径共用（此前关 EnableCraftSource
    停在已注入态直到重启）。已打开界面重开后收敛（原生重建页签，无需主动刷）。
  - **CE_gate_trace.txt 自证**（BepInEx 根目录）：Ensure 实际新增 / RemoveAll 移除前后集合
    计数落文件（仅状态迁移时写，低频；BepInEx 日志强杀不落盘故走文件自证）。

## 7. 防盗署名气泡（2026-10-14，套件统一）

- `Load()` 末尾调用 `SurvivalLog.ModShared.WelcomeTip.Install(Log)`（共享源 `ModShared/WelcomeTip.cs`，csproj 已链入）。
- 行为：进档后主角头顶显示欢迎文字（约 3 秒）——主通道走游戏官方说话队列
  `CharacterTalkManager.EnqueueTalk`（与原生气泡消息排队轮流显示、互不顶替）；管理器不可用时退
  `AgentModel.Unit_ShowHeadTalk(text, 3)` 直显。每次进档一次，回主菜单再进再弹。
- 套件全部 mod 调用，靠 `GameObject.Find("SurvivalLog.WelcomeTip")` 去重：先到者创建
  DontDestroyOnLoad ticker，其余跳过——装多个只弹一条。无 cfg 开关（防盗署名为内置行为，防剥离）。
- 文案单源 `WelcomeTip.Text`（作者 Night · 抖音号 166660371）；改文案后全部套件 mod 需重编。

---

## 8. 迭代维护清单（2026-10-28 新增）

- 版本与发版（2026-10-28 起，v2 迁移后）：版本号单源=本仓 csproj <Version>（作者定义）；单 mod 发版=本仓 .\release.ps1；ModShared 改动源=中枢仓 suite\ModShared（push_modshared 推送）。
- **储物侧栏 UI 重设计（2026-10-30，`UI-SPEC.md` 新增）**：可交互原型（7 轮迭代定稿）从
  父项目夹临时目录迁入本仓 `design-proto\`，历轮截图归档 `design-proto\shots\`（32 张，
  父夹已清空）。UI 几何/交互/持久化的唯一定义源 = 同目录 **`UI-SPEC.md`**（定稿要点：
  侧栏 428×816、画布 1536×864 恒定；网格 10 列×34px、容量只加行；柜子入口 ▾ 196px
  小菜单；**编辑入口=选中页签右侧 ✎（方案 2），双击为快捷方式**；排序 6 项+方向+按
  总价计；标签两行上限；背包固定首位+竖线；页签顺序与快捷标签**分场景记忆**）。
  原型构建 `node build-rail-proto.cjs`（输入 suite\tools\webui_src，游戏更新重跑即得
  最新官方样式），预览 `node serve.cjs` → http://127.0.0.1:8180/standalone.html。
  正式实现（TabInjector/tagfilter.page.js 演进）按 UI-SPEC 落地，落地时同步本清单。
- **侧栏 v8（2026-10-30）**：场景入口默认容器（B 键单独背包→背包页，不看柜子）；
  背包页**一键入库**（按物品分类匹配柜子标签，页签顺序优先，柜满顺延，无匹配留背包）；
  列表模式改**同名汇总行**（数量=各叠合计）；**取出右键口径定版=取 1 件，Shift+右键=
  整堆/整行**（官方 webui-rackrows「右键=快速转走一件」同口径）。原型数据层按容器
  缓存支持真实转移；v8 截图 3 张入 shots\。详见 UI-SPEC v8。
- **侧栏 v9（2026-10-30，作者反馈四连修）**：①B 键单独背包收紧为**纯背包页**
  （bagonly：柜子页签栏+全库切换一律不显示，页面就是单个背包；一键入库仍可用）；
  ②**页签柜名完整显示**（自适应宽+整行换行，去省略号）；③头部动作组定版：
  **一键整理**（官方背包 action-btn 同位同图标，同名叠合并+分类归位）+ **一键入库
  改弹窗确认**（取消/确认入库，先看件数预估）；④**整理柜场景整块替换**（官方
  rack-system 双面板→单侧栏；v8 前只切 storage 侧导致"两个背包"+残留面板样式错位）。
  修入库确认弹窗被同次点击冒泡秒关 bug（document 级关闭监听豁免）。v9 截图 3 张。
- **侧栏 v10（2026-10-30，作者反馈三连修）**：①页签栏**恒一行**（v9 的换行改横向
  滚动，柜名全名保留）；②**整理柜恢复官方双面板**——v9 整块替换把左背包删了，
  整理=背包↔柜子互转，左背包是交互主体；左面板补静态物品（须前置填充：本页 .item
  无绝对定位，追加在空格后被网格流排到视野外）+负重文案；③整理柜侧栏=**纯柜子页**
  （背包页签/一键入库不进侧栏，背包互转走官方「放入材料/全部取出」，消除"两个背包"）；
  ④标签 chips 语义写明=**筛物品非筛柜子**（本柜筛当前柜物品；全库跨柜，物品分类或
  来源柜标签命中；柜子标签还用于一键入库路由）。v10 截图 2 张。
- **侧栏 v11（2026-10-30，作者反馈）**：①**整理柜左侧背包改为自研「优化版背包
  面板」**——v10 误放回官方原版背包（作者明确：背包已改版优化，不允许再出现官方
  原版）；官方 rack-system 整体移除，注入自研 `.sr-duo` 双面板：左=背包面板（右键
  放入右侧当前柜 1 件/Shift 整堆，底部 整理+入库），右=柜子侧栏（纯柜子页，右键
  取出），转移后双面板联动；②**动作组移到页脚**（官方习惯：整理按钮原生在面板
  下方），全场景统一，入库确认弹窗锚到底部。v11 截图 2 张。
- **侧栏 v12（2026-10-30，作者反馈三连修）**：整理柜双面板**补中间转移按钮列**——
  首版自绘两按钮被否（"官方本身不就有吗，还漏了一个"），后按官方改版背包
  （BackpackUI 双背包）**逐个对齐到五按钮**：◀全部取出 / ◀分类取出(下拉) / 放入▶ /
  分类放入▶(下拉) / **按标签放入▶**（按右侧柜子标签规则，色点随切柜联动——第三连
  修补齐）；按钮样式直接用页面自带官方 .transfer-btn（不自绘），仅补 BackpackUI
  侧独有样式（下拉/putin，官方 CSS 原样）。整叠/按分类/按标签批量互转，满则跳过
  计数；主侧栏渲染连带刷新背包面板。实测按标签放入 16 件（材料·零件）、切医疗柜后
  15 件（医疗）。v12 截图 2 张。
- **储物侧栏正式实现落地（2026-10-30，cerail-storage-rail 分支，T1-T13）**：rail 全量落地
  （数据契约 v4/命令层/12+1 场景装配/双面板/一键入库整理）+ [Rail] Enable 门 + 旧 tagfilter
  railOn 让位门 + 版本 1.8.0 发版收尾；正式实现全貌、契约/命令/装配机制与实机校准点见 **§9**。

## 9. 储物侧栏正式实现（CERail，2026-10-30；v1.8.2 全场景壳架构收口）

> 计划/任务史：`.superpowers/sdd/2026-10-30-cerail-storage-rail\`（T1 取证 → T13 门控发版，
> 十三份任务报告逐项留痕）；UI 几何/交互唯一定义源 = 同目录 `UI-SPEC.md`（**v13 动作保真
> 总纲版，2026-10-31**——§0 红线：物品格=官方 DOM 原件，官方动作保真一票否决）；
> 字段语义取证单源 = `docs/superpowers/plans/2026-10-30-cerail-spike-findings.md`；
> v1.8.2 收口计划 = `docs/superpowers/plans/2026-10-31-cerail-v182-full-shell.md`。
> 本节记实现全貌与决策；原型迭代史（v1-v12）在 §8 与 UI-SPEC §6，不重复。
> **v1.8.2 装配总纲（全 12+1 场景统一）**：壳（自绘 chrome）+ 物品格官方 DOM 原件
> （reparent）+ 命令通道（仅新增整柜批量动作 + rackOpen）。机器页/BackpackUI/Trade =
> 壳占官方面板原位 + 官方格容器进 #srGridHost；整理柜 = 三段壳（官方左面板/官方中段
> 两按钮/官方右面板进壳，作用域容器继承 id=rackSystem+class=rack-system，见 railui.page.js
> mount rack 分支——中段 mod 三按钮 2026-11-07 作者实机对账裁决整链退役：材料架特殊，
> 与其他柜子不一样，转移列只有官方两按钮「放入材料/全部取出」）；跨柜 = rackOpen（C# 重放官方
> Ac_MaterialRack_Open.SendAction → state 整体重绑 → 官方行组件原生重渲染）。
> 自绘格路径（BAGPANEL/renderBagPanel/bindBagPanel/duo 自绘柜格/列表行右键）已全删。

### 9.1 范围与正交性决策

- **12+1 场景**：BackpackUI（bagonly 纯背包）/ MaterialRack（自研双面板 duo）/ Cooking /
  BrewPanel / RatCage / DyePanel / Compressor / Shredder / GreenhouseBuild / ToolTable /
  Trade（iframe id 实测='Trade'，非 TradeUI）/ DroneHub，共 12 页 SCENES 表；温室工程台
  GreenhouseBuild 与粉碎机同款 cart 族适配（原型未单列，实现同表覆盖）。
  官方背包面板列整体替换为固定侧栏，界面其余部分不改动。
- **ToolTablePruner 不动（T13 定版决策）**：工作台 CabinetTabs 修剪（§2.7 制作卡顿治理）
  与 rail 正交——CabinetTabs 是 C# 状态数据源，仍驱动官方自动取料
  （GetAllLinkedOwnerIds）与重算成本；rail 只替换显示层宿主面板、不读不写 CabinetTabs
  （侧栏容器行来自 CabinetCatalog.AllContainers）。修剪继续有效且必须保留：关掉=工作台
  高频全量重算回归（卡顿），留着=对 rail 零影响。侧栏上架后工作台旧 DOM 筛选
  （tagfilter 对 ToolTable 页）由 railOn 让位门停用（§9.6），但**修剪≠筛选**：前者是
  扫描成本治理（C# 列表），后者是显示层（DOM）。

### 9.2 文件表

| 文件 | 职责 |
|---|---|
| `railui.page.js` | 内嵌资源 JS：契约 v4 消费（setData）、12 页装配循环（scan/ensureMounted/宿主替换/桩/观察器）、侧栏渲染与全部交互、命令出队（`__CERAIL__.cmd/drain`）、整理柜双面板与转移列 |
| `railui.css` | 内嵌资源 CSS：侧栏几何 !important 锁死（画布 1536×864/侧栏 428×816/网格 10 列×34px）；文本经 `__CERAIL_CSS__` 随 bootstrap 单资源注入 |
| `RailUi.cs` | 推送与注入通道：Tick（0.5s 快通道）= cfg 门 → Pump → bootstrap 注入+探活 ForceRepublish → drain → rev 门控 setData |
| `RailData.cs` | 数据层：12 场景表（IsUIActive）、契约 v4 组装（白名单遍历/rev 签名/VD_MAP/临期 flags/BAG_OWNER 三级兜底/懒缓存）、RefreshMeta（5s 元数据） |
| `RailCommands.cs` | 命令层：drain 解析入队（回调只解析）+ Pump 主帧串行（≤8 条/帧）+ 11 op 官方 API 直调 + cerail_names.json 持久化 + ctx.lastTidyFail 一次性标志 |
| `RailJson.cs` | 微型 JSON 解析器（纯托管零依赖，回调线程安全；非预期输入抛 FormatException 整批丢弃） |
| `tools/railjson-test` | RailJson 行为基线（13 断言，Compile Include 链源码——解析器改动必过） |
| `design-proto/fixtures/` | 12 官方模板字节级快照（Trade 源=TradeUI.html；五页渲染段带 T9 守卫注释） |
| `design-proto/railui-harness.html` | 测试床一（iframe 域）：真 railui.page.js 的数据消费/渲染/命令 mock 执行器 |
| `design-proto/railui-root-harness.html` | 测试床二（Root 域）：仿 Root + 12 iframe 真装配循环、桩回归、消息模拟层（forge→按族回发）、包装链共存断言原料（preWrapChain） |

两测试床由外部 Playwright 驱动（serve.cjs 8180），历轮驱动脚本留档
`.superpowers/sdd/2026-10-30-cerail-storage-rail\tmp-t8/t9/t11/t12\`。JS 改动纪律同 §2.6：
`node --check` + 两床全绿 + 0 控制台错误。

### 9.3 数据契约 v4（C#→JS，`window.__CERAIL__.setData(json)`）

```json
{ "rev": 7,
  "ctx": { "page": "Cooking", "family": "bag", "bagOnly": false,
           "rackOwner": 0, "bagCap": 42, "lastTidyFail": false },
  "bag": 900001,
  "ctn":  [[ownerId,"名","c|f|r",cap,tagId...]],
  "lib":  [[tagId,"名",dim,order,"iconKey","color"]],
  "icfg": [[cfgId,"名","图标URL",tradeValue,stackLimit,catId,subCatId,"分类名",life,v1..v5]],
  "items": { "bag": [[instanceId,cfgId,count,timeLeftSec,x,y,w,h,flags]],
             "<ownerId>": [...] } }
```

- flags：bit0=污染 / bit1=过期（可腐坏且 TimeLeft≤0）/ bit2=临期（≤ratio×OriginalTimeLeft
  或 ≤maxDays×86400，阈值取 GameKey.GlobalSetting_NearExpiry_Ratio/_MaxDays，异常兜底 0.2/3）。
- v1..5 按 VD_MAP（findings §1 定案）：饱食/心态/精力/恒 0（无令牌）/生命；thirst 退役。
- icfg 行按 cfgId 共享取 Config 值（InstanceVD 实例覆盖不折算，校准点 T14）；图标 =
  Config_Item.WebIcon 原样字符串（ICON_RULE：勿拼前缀勿加工）。
- BAG_OWNER 三级兜底：活动页 `State_Web_*.PlayerBagOwnerId`（8 页有此字段）→ 会话缓存 →
  `State_Data_Player.PlayerId` → 仍不可得 BuildJson 返 null 整包不推（等下一周期）。
- 红线：OwnerCache 混有地面掉落虚拟 owner——**绝不 foreach 整个 OwnerCache**，只按白名单
  （CabinetCatalog.AllContainers ownerIds ∪ 背包 owner）TryGetValue 逐 owner 取；State/Reducer 只读。
- 推送门控三层：① 无 rail 场景（12 页 IsUIActive 全否）不推（清 _lastPage）；
  ② rev 签名（容器/物品/背包 owner/rackOwner/页签场景）未变且 ctx.page 未切不推；
  ③ bootstrap 探活「从无到有」即 ForceRepublish（WebView 重建后 rev 未变也要推一包）。

### 9.4 cmd 命令通道（JS→C#，`__CERAIL__.drain()` 返回 + 11 op）

两段式：**drain 回调（Vuplex 线程）只解析入队**（ConcurrentQueue）→ **Pump 主帧串行执行**
（0.5s 快通道开头、场景门控之前——点完即关界面的存量命令也执行），每帧 ≤8 条，
批量末尾统一 ForceRepublish 一次；积压 ≥32 抑流（本周期不发 drain）。

| op | 负载 | 官方 API |
|---|---|---|
| rackOpen | {owner} | v1.8.2：`Ac_MaterialRack_Open.SendAction(owner, target=owner, cfgId)` 官方动作重放 → RA_Open 整体重绑 State_Web_MaterialRack → 官方行组件原生重渲染；门=MaterialRack UI 活跃（防关页重拉）；TargetId 口径=C1 校准点（§9.7） |
| take | {ids, all, from} | all=false 只取第一叠 1 件（SplitItem 拆 1）→ 背包；all=true 整叠/整批 TryQuickMoveItems |
| put | {ids, all, to} | 背包→柜（整理柜左面板右键），口径同 take |
| takeAll / putAll | {from} / {to} | ItemManager.TryMoveBagAll |
| takeCat / putCat | {from/to, cat} | 按 Config_Item.Category 过滤整批 → TryQuickMoveItems |
| putTag | {to} | 读 to 的 GetRule() 标签名集合，背包物品分类名命中整批入柜（TagIds 同一备份读取通道，GetRule 语义 T14 校准——并入 §9.7 #6） |
| tidy | {owner} | SortContainerForHub（官方排序）+ MergeStacksForHub（同名合并）——三路方案，实效校准见 §9.7 |
| storeAll | {order:[...]} | §4.7 路由：分类名↔柜标签名、order 顺序优先、柜满顺延、无匹配留背包；order 非白名单 id 跳过+警告 |
| rename | {owner, name} | mod 侧 cerail_names.json（≤8 字截断，坏文件弃用重建） |
| setTags | {owner, tags} | FurnitureTagComponent.SetRule（接口代理经 TryCast）；tagId 过 Config_FurnitureTag_Dict 白名单，未知剔除，空数组仍 SetRule（=清标签） |

红线对照（suite/docs/03）：① 回调只入队、执行全在主帧 Pump ✅；② OwnerCache 只白名单，
非白名单 owner 整条丢弃+LogWarning ✅；③ 不克隆物品/不置零源堆/不碰 State/Reducer，只用
官方 API ✅；④ id 查无静默跳过计数不中断整批 ✅；⑤ setTags 白名单剔除 ✅；⑥ 每帧 8 条+
批量末尾一次重推 ✅。结果回传无 JS 通道：数据差量自然体现 + 日志；tidy 失败经
ctx.lastTidyFail 一次性标志（推出即清）让 JS toast 降级文案。

### 9.5 装配机制（railui.page.js）

- **宿主替换**：SCENES 表 12 页各带运行时 host 选择器，命中即原位替换为 #srp（幂等：
  宿主复活检测→重装配）。Trade 教训（T8 评审 Critical）：`.cols>.col` 裸选择器在运行时
  .col 兄弟 3 个时会错命中中列→「在位不变量」恒假→级联摘毁官方两列；必须 `:first-child`
  收窄（替换后首子=#srp 非 .col → 选择器归 null=「宿主未复活」成立）。
- **桩节点注入（stubs）**：宿主替换后，官方页面自身 BagMsg/StatusMsg 渲染段的 live
  $()/getElementById/类查询解引用被摘节点 → 每条官方推送必抛 TypeError、中断 handler
  后续逻辑（机器功能区显示冻结；五页评审实锤首抛：Compressor `$('tabs')`、Shredder/
  GreenhouseBuild `$('tabPinned')`、MaterialRack `$('wtText')`、ToolTable
  `getElementById('backpack-grid')`、ToolTable StatusMsg `.weight-text` 类查询无守卫）。
  stubs=该页宿主子树内被官方 JS 查询的全部渲染目标（id 桩+类名桩），按 SCENES.stubs
  声明驱动、不写死页名；Vue 页（BackpackUI/Trade）宿主内无被查询目标=空列表不建桩。
- **观察器重挂**：iframe 文档级 MutationObserver + 500ms interval 双保险 + `__CERAIL__.scan()`
  手动触发（测试用）；iframe id 对 SCENES 键，`ID_ALIAS`（{Backpack:'BackpackUI'}）归一
  静态默认 id 差异；宿主复活→旧 rail 摘除→重装配（真实路径 3ms 实测）。
- **clickThrough**：官方 webui-core 的交互同步清单（button/[data-interactive]）——rail 全部
  控件用 `<button>`（弹层选项行再加 data-interactive 双保险），点击穿透 Unity 原生生效。
- **缩放**：wrap 挂宿主原位=官方 createViewportFit/applyViewportFit 的 zoom 容器内，侧栏
  天然跟随页面缩放（T8 裁定 5；恒定抖动则改挂外层，代码注释已留改法——校准点 §9.7）。
- **CSS 单资源**：rail DOM 在 iframe 文档、Root 文档样式管不到——railui.css 文本经
  `__CERAIL_CSS__` 随 bootstrap 进 Root，由装配区按 iframe 文档注入 style#srpRail。

### 9.6 cfg 门与旧层让位（T8/T13）

- **[Rail] Enable（T8）**：false → RailUi.Tick 首行 return——bootstrap 注入/数据推送/drain
  （含 Pump）全停；已注入界面的存量 rail 随界面重开由原生重建清除（与 Filter 同策略，不主动清）。
- **旧 tagfilter railOn 让位门（T13）**：TagFilter.BuildDataJson 数据段追加
  `"railOn":true|false`（=RailUi.Enabled，与 cfg 门同一语义源）；tagfilter.page.js 收数后存
  `S.railOn` 全局标志，四处消费点最小侵入早退：
  - `tryHold` 首行 return false——A-D 消息层扣发+伪造切换全停，消息原样放行；
  - `applyFrame` 在「还原已藏页签」之后早退——页签隐藏/弹回跳过，且 cfg 热翻 railOn 后
    不残留旧 display:none；
  - `refreshDD` 与固定视图页（food/material）同路——摘除遗留下拉/包裹器/弹出层；
  - `setData` 存标志（数据段缺省=false）。
  false=旧行为完全不变（回退态）；数据推送本身保留（owners/lib/scenario 照常直推，无害）。
  页级粒度不需要：rail 开=全局让位——tagfilter scenario 表 10 页全在 rail 12 页之内
  （BackpackUI/MaterialRack 本就不进筛选名单）。官方页签已随宿主面板移除，跳过旧筛选
  是防其作用于不存在 DOM 报错。

### 9.7 T14 实机校准点汇总（T1-T13 遗留，一处收拢）

| # | 校准点 | 来源 | 判定 / 翻法 |
|---|---|---|---|
| 1 | Backpack/MaterialRack iframe id | T8 | 开页看 `[CERail] scene mounted: <键> (iframe#<id>)`；'Backpack' 别名归一已覆盖；实测既非 'BackpackUI' 亦非 'Backpack' → 回填 SCENES/ID_ALIAS（一行） |
| 2 | PlayerBagOwnerId 兜底链 | T6 | Verbose 下一条日志定案 8 页直读值==PlayerId 假设；不等则以会话缓存为唯一兜底（代码顺序已如此） |
| 3 | TimeLeft 单位 | T6 | **2026-11-01 定案=游戏小时**（ProjectCook DaysLeftOf ÷24 成天同源；ItemFlags 86400 常量已改 24；缺陷单#1 随 RailSortMath 移植一并定案） |
| 4 | 缩放挂层 | T8 裁定5 | 小窗口开烹饪/交易页看 rail 是否随官方 zoom、有无恒定抖动；抖动 → wrap 改挂 zoom 容器外层（注释留改法）；角标 zoom 归一已按 rect/offsetWidth 比值（nbBadges 同款，缺陷单#1） |
| 5 | VD_MAP 四物核对 | T1/T6 | **2026-11-01 起排序/角标数值口径=RailSortMath（ProjectCook 移植：实例 InstanceEffectEnd/InstanceVD→配置效果→天赋管线），不再用裸 Config VD**；icfg v1..v5 仍为配置级（列表/兜底用）；对照以 ProjectCook 角标并排为准 |
| 6 | SetRule TryCast 门 | T7 | 首测 setTags 即验（`kept=N ok=True`）；代理转换不命中 → 翻 set_TagIds 直写（OpSetTags 注释已留备选）；putTag 读 TagIds 同通道一并验（按标签放入后柜收件+moved>0=读取路成立） |
| 7 | SortContainerForHub 合并实效 | T7/T12 | 两叠同名同柜 tidy：叠数减少=路线成立；不变（调用成功不合并）→ 翻 OpTidy 降级③置失败标记（一行改动，JS 降级 toast 已就位） |
| 8 | silent 参数 | T7 | TryQuickMoveItems SilentQuickMove=true（无官方 toast，结果经数据回推自渲染）；实测期望官方 toast UX → 翻 false |
| 9 | 五页桩+StatusMsg 零异常 | T8/T9 | 实机开 Compressor/Shredder/GreenhouseBuild/MaterialRack/ToolTable 看控制台（harness 已零异常）；游戏改版页面按 buildStubs 注释流程复扫 |
| 10 | XFER 竞态观察 | T10 | 在途恒一笔（后发覆盖前发）与「单场景活跃」装配语义一致；实机连点五按钮/右键看末次命令 toast 口径观感 |
| 11 | OpTidy 白名单丢弃路 | T7 | 非 Whitelisted owner（柜子拆掉后的残留入口等）整条丢弃+LogWarning——实机观察触发面与日志可读性 |
| 12 | **C1：rackOpen TargetId 口径** | v1.8.2 | 开 Verbose 点柜签切柜：日志打「rackOpen 前态 RackOwnerId/CurrentFurnitureId → 重放 Ac_MaterialRack_Open(owner,target,cfg)」——切柜后 rackTitle/行内容重渲染=RackOwnerId 跟随即成立；不重绑（日志前后态不变）→ TargetId 试 State.CurrentFurnitureId 口径（OpRackOpen 一行改动）。附观察：RA_Open 副作用（声音/未读标记）、冰箱 f/柜子 c 经 rackOpen 的行渲染 |
| 13 | C1b：rack 装配实机目验 | v1.8.2 | 整理柜三段布局（作用域容器 fit 测量不抖动）、飞行动画层落位、机器人开关在位、groundDock 障碍判定（拖出地面落点）；官方 PUT_ALL/TAKE_ALL 作用于 rackOpen 切换后柜 |
| 14 | **C2：A/D 宽度守卫口径** | v1.8.7 | 十页开界面按 A/D：官方页签栏 reparent 进 #srTabs 槽后可见宽>0（mount harness 判据）应过 RA_SwitchTabByKey 守卫——步进不响应则守卫另有口径（C# 反汇编 RA_SwitchTabByKey 复核） |
| 15 | C3：tabdrop 官方链复验 | v1.8.7 | 十页拖物品到页签转柜（含锁定/满柜 toast）、拖页签排序（十页×持久化=cerail_pinorder.json 重开自愈）、A/D 步进=显示序邻居 |
| 16 | C4：Trade「装配后数据才到」 | v1.8.7 | Vue v-if 页：探针实证「rail 装配后 bagTabs 从 ≤1 涨到 >1」时 Vue 把 .bag-tabs 建进**脱离树**（旧 .col 被替换后 vdom 仍指它）不可见——真机开页数据先于装配不触发；若实测出现（交易容器中途增加），回退=该页保留 ▾ 菜单跳柜或整帧重开 |
| 17 | C5：视图对账开页瞬间 | v1.8.7 | 官方开页重建数组（全量）→TabGate 0.5s 内收窄——肉眼确认无刷屏感（与注入页补挂节拍一致）；cart 族 Index/ActiveTab 平移后点击落点正确 |

> 表下备注（T14 收尾补）：① icfg 的 subCatId 列**原样透出**、本版不消费——侧栏分类显示走
> 主类目名常量表（RailData.CategoryNames），subCatId 的 Name_Local 取数路径已在 RailData.cs
> 头注定位（Config_Item.SubCategory → 子类目表），后续要用按该路径取，不属校准项；
> ② 路径基准统一：本节与 §9.2 文中 `tools/` 均指**仓库根** tools/（railjson-test），
> `railui.page.js`/`railui.css`/`design-proto/` 均在 mod 目录（SurvivalLog.CabinetEverywhere/）下。

### 9.8 v1.8.7 页签区还原官方设计（官方页签栏 DOM 原件 + 视图/排序/筛选状态层收口）

> 作者令（2026-11-03）：「页签区还原为官方的设计。保留官方原有功能（A/D 切页签、拖物品
> 到页签转柜），添加我们自己的设计（页签拖拽排序不影响 A/D；场景视图柜子直达）。」

- **根因**：v1.8.x 宿主替换把官方页签栏**销毁**（display:none 桩），A/D（C#
  `ContainerTabHotKey→RA_SwitchTabByKey`，各面板「页签栏宽度>0」守卫）与拖物到页签
  （官方 `webui-tabdrop` 真件矩形命中）随之失效；rail 的 stepGuard 拦截重定向只是补救。
- **T1 官方页签栏还原**：`SCENES.tabs` 逐页指路（bag 族 `#bagTabs`/tt·cart `.left-tabs`/
  Compressor `#tabs`/Trade `.bag-tabs`），mount 在 buildStubs **前**把官方页签栏 DOM 原件
  reparent 进壳的 `#srTabs` 槽（页签类桩自愈跳过；`ensureTabsInSlot` 每周期兜底）。自绘
  页签行与 stepGuard/releasePending 拦截层整体退役——A/D/点击/active/滚动/锁定/tabdrop
  全官方原生。CSS 只做槽布局+抵消官方栏竖直外边距（**勿覆写 width/min-width**——官方
  `width:0;min-width:100%` 撑满技法，harness 实测覆写 min-width:0 会压成 0 宽）。
- **T2 场景视图状态层收口（TabGate.cs 新层）**：视图谓词（与 JS viewAllows/pruner.Allows
  同语义合一+Kind 规则：Food=冰箱全显+食物域柜/Material=材料·工具柜+架、冰箱藏/
  Browser=全显）落 C# 对账：**官方数组=可见集** ⇒ A/D 官方步进天然只落可见页签（十七轮
  扣发工程退役，tagfilter 保留为 railOn=false 回退通道）。写者纪律=单写者：bag×4 在
  TabInjector 内联（注入集按视图过滤+移出不匹配原生条目+随移除解除会话防重标记）、
  ToolTable=Pruner 存量机制、**TabGate 管 DroneHub（BagTabs，与烹饪族同构）/粉碎机·温室·
  压制机（CartTabs+ActiveTab Index 平移舞步）/交易（BagTabs=`List<BagTabEntry>` POCO，
  attr 制无下标耦合，pin/player 条目恒留）**。通用纪律：非容器表 owner 永不动、活动页签
  本轮不剪、移出才 Repush、`[Filter] Enable` 关=全显。
- **T3 页签拖拽排序**：官方页签上叠 HTML5 dnd（bindPinDrag 验证过的手法；官方元素只加
  draggable+自模块类名，官方监听零触碰）——drop 按族取身份（Cooking `_ownerId`、
  DroneHub/Trade `data-owner`、RatCage/Brew/Dye/tt/cart 位序对 TABS 缓存；锁定页签不可拖、
  身份解析不出即弃、drop 按现 DOM 现算序）→ `cmd pinOrder` → `cerail_pinorder.json`
  （页键全十页）→ 各页轮询 ApplyOrder 重排+Repush → 官方按新序重建，**A/D=数组邻居天然
  跟随新序（零拦截）**。`srp_pin_order_<scene>` localStorage 读写路退役（C# 文件唯一权威；
  storeAll 路由序改读 TABS 官方数组序）。
- **T4 Browser 下拉（状态层版）→ v1.8.9 整链退役**：v1.8.7 曾在页签行 ▾ 左侧加筛选钮
  （全部柜子(0)/其他(未打标签)/逐标签 → `cmd setFilter` → `cerail_filter.json` → TabGate
  `SelMatch` 收窄）。作者令「全部柜子按钮有时能看到有时看不到，很奇怪……没什么用，删了」
  ——按钮/弹层/命令/持久化/收窄五段全拆（TabGate `Judge`/`RemoveUndesired` 去参、
  `cerail_filter.json` 与 `srp_filter_<scene>` 键残留无消费方自然失效）。
- **取证**（gamekb dump.cs 2026-10-23）：DroneHub `BagTabs@0xF8`+`BagOwnerId@0xE8`；cart
  三页 `CartTabs`/`ActiveTab`/`CartOwnerId`；Trade `BagTabs@0x100`（公有字段
  owner/name/fridge/player/cols/rows/rack/rackCfg/pin，无 Index）+`OwnerId@0x28`（active）。
- **回归**：mount harness tabs 断言 **40/40**（十页：官方页签栏在槽/非桩/可见宽>0/官方
  BagMsg 渲染落槽/自绘行退役）；switch-cabinet 重接**官方页签点击**（附录 A 六族签名
  全部由官方事件复现，27/27；驱动内 rack 段环境性超时=改造前同败，SKIP 放行）；
  tagfilter-gate 15/15。遗留：Trade Vue v-if「装配后数据才到」走脱离树（C4 校准）；本机
  游戏更新中 BepInEx core 被清空（构建临时改指 suite/release 基座验证 0 错，恢复后重编）。



## 附录 A：白盒穷举表（2026-10-17，T10；十七+轮教训的对照基线）

**方法**：直读游戏目录 `WebUI\UI\*\*.html`（`E:\SteamLibrary\...\StreamingAssets\WebUI\`），
全库 grep 页签数组字段（cabinetTabs/bagTabs/cartTabs/bagTabsJson）命中**恰好 10 页**；逐页读
registerHandlers 段与 active 字段读取处填表；对照 `tagfilter.page.js` 拦截链：
wrapRelay 的 hasActive 判定字段清单 **{bagOwnerId, bagOwnerKey, activeLeftTab, activeTab}**、
tryHold/readActive 各族 active 读取、forgeSwitch 各族事件签名、detectC 族别判定。

| 页面（html） | 消息类型 | 页签数组字段 | active 字段 | 切换事件+负载（页面原生） | 族别 detectC | hasActive 覆盖 | forgeSwitch 签名一致 |
|---|---|---|---|---|---|---|---|
| ToolTable 工作台 | WebUI_ToolTable_BagMsg | cabinetTabs | activeLeftTab（0=背包/1=抽屉/≥2=柜子下标+2；另带 bagOwnerId=背包，非 active） | TAB_SWITCH {tab:int} | tt：#leftTabsScroll/.cabinet-tab，offset 0；pin 背包=栏外 .left-tab-pinned；抽屉 #tab-drawer 在 scroll 内但无 .cabinet-tab 类（不在 cands） | activeLeftTab ✓（bagOwnerId 亦在清单） | tt：tab=j+offset+2 ✓；edge：#tab-drawer→1、其余（tab-bag）→0 ✓ |
| Cooking 烹饪 | WebUI_Cooking_BagMsg | bagTabs | bagOwnerId | SWITCH_BAG {ownerId:int} | bag：#bagTabsScroll/.bag-tab，pin=tabs[0]@#bagTabPinned（.bag-tab-pinned-slot） | bagOwnerId ✓ | bag：parseInt(arr[j+1]) 数字 ✓；edge pin=arr[0] ✓ |
| RatCage 老鼠笼 | WebUI_RatCage_BagMsg | bagTabs | bagOwnerId | SWITCH_BAG {ownerId:int} | bag（同上） | ✓ | ✓ |
| BrewPanel 酿酒桶 | WebUI_Brew_BagMsg | bagTabs | bagOwnerId | SWITCH_BAG {ownerId:int} | bag（同上） | ✓ | ✓ |
| DyePanel 颜料桶 | WebUI_Dye_BagMsg | bagTabs | bagOwnerId | SWITCH_BAG {ownerId:int} | bag（同上；2026-10-17 PollDye 注入自动覆盖） | ✓ | ✓ |
| DroneHub 调度机队 | WebUI_DroneHub_BagMsg | bagTabs | bagOwnerId | SWITCH_BAG {ownerId:int} | bag（**#bagTabsScroll 先于 trade 判定**——容器 class 与 TradeUI 同名 .bag-tabs-scroll，先判 trade 会误读 bagOwnerKey 全部静默放行，十八轮 misB 实锤） | ✓ | ✓ |
| TradeUI 无人机交易 | WebUI_Trade_BagMsg | bagTabsJson（JSON 字符串，条目 .owner） | bagOwnerKey | SWITCH_BAG {ownerId:String(t.owner)} | trade：.bag-tabs-scroll .bag-tab[data-owner]（attr 制，Vue 页） | bagOwnerKey ✓ | trade：String(data-owner) **attr 直读，禁位置映射**（十一轮错位→消息风暴教训）✓；edge pin 自带 data-owner ✓ |
| Shredder 粉碎机 | WebUI_Shredder_BagMsg | cartTabs | activeTab | TAB_SWITCH {tab:int} | cart：#tabsScroll/.left-tab，pin=tabs[0]@#tabPinned（.left-tab-pinned） | activeTab ✓ | cart：tab=j+offset（pin 分离时=1）✓；edge pin→tab 0 ✓ |
| GreenhouseBuild 温室工程台 | WebUI_GreenhouseBuild_BagMsg | cartTabs | activeTab | TAB_SWITCH {tab:int} | cart（结构与粉碎机同：#tabPinned+#tabsScroll） | activeTab ✓ | ✓ |
| Compressor 口粮压制机 | WebUI_Compressor_BagMsg | cartTabs | activeTab | TAB_SWITCH {tab:int}（locked 页签 disabled 不绑点击） | cart0：#tabs/.left-tab，offset 0，**无 pin 分离**（全部页签同容器） | activeTab ✓ | cart0：tab=j ✓；locked 页签 disabled 被 isTabBtn/nearestVisible 排除，不会成为弹回目标 ✓ |

**覆盖结论**：10 页的 active 字段全部 ∈ hasActive 清单 {bagOwnerId/bagOwnerKey/activeLeftTab/activeTab}；
各族切换事件负载与 forgeSwitch 逐页同型（数字/字符串类型差异已按族处理：bag=数字、trade=字符串）；
extractTabs 的数组字段读取顺序（bagTabsJson → cabinetTabs → bagTabs → cartTabs）覆盖全部四种字段名；
detectC 五分支（tt/bag/trade/cart/cart0）恰好覆盖 10 页 DOM 且判定顺序正确（bag 先于 trade）。
**未发现缺口。**

**排除页核对**（grep 佐证，防漏网）：BackpackUI 的 TabsJson=背包标签编辑数据（非容器页签切换）；
MaterialRack/AidDepot/FeedingUI 等只收 bagOwnerId（单包视图）无页签数组；全库无第 11 个页签数组字段页。

**维护约定**：游戏更新后若某页改字段/改 DOM，对照本表即可定位缺口（某页 active 字段不在
hasActive 清单=轻量消息漏扣=闪；事件签名不符=伪造失效/错位）。改 JS 前先更新本表。

## 附录 B：原 CabinetEverywhere 设计实录（2026-10-10/11 取证与排障，合并前文档原文保留）

### B1. 柜子名单自动发现（2026-10-10）

- 扫 `ConfigManager._Config_Furniture_Dict`：`BagId>0 && FurnitureType==2(Storage)` 且非冷链电器
  （与原生 CollectFridges 同判定），套用户 Include/Exclude。
- 默认排除 BagId：110000/110001/110008（置物架系——工作台已有原生物料架左栏，110001 与工具柜
  共用包且工具柜已在官方白名单）、5001/5002（燃料炉/电烤箱，烹饪电器）。
- 实测 37 条入选（箱子/大储物柜/收纳架/储物柜/橱柜/金属柜 380/储物柜 383/工具柜 406/普通储物柜
  435/保险箱/800xx 探索图储物柜等）。注意：FurnitureType 并非"储藏"唯一权威（9120 金属柜等场景
  固定物是 Type=0），但可放置的家柜族全在 Type=2 内；Type=0 的床头柜/纸箱/衣柜默认不含，要可加
  IncludeFurnitureIds。
- 家中实例枚举：单遍直扫 `AgentManager.agentList`（与原生 GetFurnituresWithBag 同一数据源）。
  tab 按实例逐个出（多柜多 tab，与冰箱同语义）。
- **置物架语义**：小型(bag 1001)/中型(110001)/大型(110000)/超大型(110008)全系列默认收录
  （用户明确要求）；110001 与工具柜 70006 共用包不影响（tab 按家具实例走）。
- **配置名单两轮演进**：默认收录从"Type==2 储藏类"放宽为"**全部带储物包**"，仅排除非储物：
  厨房电器（5001-5006/5011）、机器功能槽（5007-5009/5014 老鼠笼/5015 粉碎机/5017 口粮机/5020 暖房台/
  115004 酿酒桶）、围栏 3001、吊篮 1050、门 1060、窗 1014、床 10001、垃圾桶 10004、无人机 1008；
  载具与自制工具台(313)与纸箱共用包，按家具 ID 排除（1024-1028/42033/313）。
  注意 FurnitureType 不可靠（9xxx 场景固定储物柜是 Type=0，衣柜/抽屉柜/床头柜也是 Type=0）。

### B2. 性能（2026-10-11 排障副产物）

直扫循环的判定顺序=性能——先 `ConfigIds.Contains(cfgId)`（廉价，滤掉 ~90% 家具）→ 主图严格
相等短路 → 仅非主图柜子走 `IsHomeMap`（内部含主角查询+两次配置查询，较重）。曾因对所有家具
逐个调 IsHomeMap 造成周期性卡顿（用户感知为"制作完成卡几秒"）。

### B3. 诊断工具

`DumpFurniture=true`（cfg 热改约 5s 生效）→ 全量列出 agentList 家具
（owner/map/IsHomeMap/floor/locked/入选判定）；`FlushDump` 有双保险（世界已建 + 数据非空），
避免加载屏空消费标志（曾踩坑）。

### B4. 排障实录（2026-10-11，"新柜子不生效"四连根因）

用户报告"新制作的柜子只在部分界面生效"，逐层排查出**四个独立根因**，全部已修：

1. **家地图组判定**（核心）：家的地下室是**另一张地图 ID**（与主图同属"家地图组"）。原生
   `GetFurnituresWithBag(mapId, true,…)` 的 b1 分支走 `AgentManager.IsHomeMap(furnMap)`（含同组判定）；
   mod 直扫若用严格 `furnMap == GetHomeMapId()` 会**误杀地下室全部家具**（症状：工作台能看到、
   注入式界面看不到——原生枚举认、mod 枚举不认）。修法：`fm == mapId || am.IsHomeMap(fm)` 短路。
   注意：GetFurnituresWithBag 的另两个 bool（b2=ConfigManager 判定 / b3=[agent+0x76] 过滤）未解码，
   b1 分支已覆盖主图+同组。
2. **WebUI 推送是脏标记制**：`ObservableList.Add` 后界面不会自动收到 bagTabs——必须经
   `WebUIVm.MarkAllMsgDirty() + OnMsgChange()`（`GetWebUILayer().GetWebUI(type, out vm)` 取 VM）。
   `ReduxUISystem.TriggerStateSubscribe` 是 C# 侧订阅通道，**推不到 JS**（实测无效，勿再用）。
3. **Redux 包镜像**：`GetBagData` 对 `State_Data_Item.BagCache` 直接索引（缺失即抛）——新摆放家具
   的包要重读档才登记。mod 每轮补全缺失条目（BagCache[owner]=BagId + 空 OwnerCache，与读档后
   状态一致）。实测用户场景中镜像已在（未触发补全），保留为兜底。
4. **配置名单两轮演进**：见 B1 末段（默认名单从储藏类放宽为全带包）。

## 附录 C：原 CabinetTagFilter 设计实录（2026-10-14~17，合并前文档全文保留 + 演进史补全）

> 原 mod `SurvivalLog.CabinetTagFilter`（v1.3.0 拆分独立 → 2026-10-17 并回本 mod）的设计文档
> 原文。其中"独立 mod/可单独安装"类表述为历史状态（合并后失效）；代码结构表对应合并前文件名。

### C1. 功能定位（原文）

在带容器页签的界面（工作台/烹饪/老鼠笼/酿酒/无人机交易/无人机站/粉碎机/压缩机，共 8 个——
2026-10-17 后为 10 个：并入颜料桶/温室）的页签栏注入"按标签筛选"下拉框：选中标签后**实时只
显示带该标签的容器页签**（背包页签不受影响）。

- 标签用游戏官方的"柜子标签规则"（背包界面给柜子设置的同一套，机器人按标签归置共用）。
- （历史表述）独立 mod，不依赖其他 mod：容器页签来自游戏原生（冰箱/工具柜）或储藏柜直达
  （CabinetEverywhere）注入的柜子——本 mod 只做显示层筛选，两者可各自单独安装。
- 不改存档、不改游戏文件、不改任何下发给界面的数据，删 dll 即还原。

### C2. 用户可见行为（2026-10-14 第三轮定版，原文）

- 下拉选项 = **全部柜子** + 完整标签库：食物维度汇总为**一个"食物"**（Dim 4 代表，命中任何
  Dim 1-4 食物标签——柜子只挂"肉类"这类细分标签也能被"食物"筛出），物资维度（Dim 0：材料/工具/
  燃料/药品/日用品/书刊/电器/特殊/杂项等）逐个列出，按官方 Order 排序。
  （第二版曾按"柜子实际用到的标签"裁剪选项，空标签存档里只剩材料架伪标签一项，困惑，弃用。）
- 选中态存 localStorage（v2 为 `sltf_sel_v2` 全局共享；2026-10-17 v3 起按界面记忆 `sltf_sel_v3`）。
- 冰箱页签一并参与筛选（无匹配标签即隐藏）；可打标签的冰箱按其标签走。
- 材料架不能打标签但只能放材料：自动补"材料"**伪标签**——筛"材料"时显示，筛其他标签时隐藏。
  从"材料"拆出的细分标签（防御耗材等）不含材料架（只认材料主标签）。
- 筛选后若当前打开的页签被藏掉，自动切到第一个可见页签。
- **A/D 快捷键切页签跳过被藏柜子**（2026-10-15 方向感知弹回）：官方 A/D 步进是 C# 侧
  `ContainerTabHotKey.SendSwitchTab → 各面板 RA_SwitchTabByKey` 的"下标±1"（反汇编实证，
  ToolTable=`ActiveLeftTab+dir`、越界不动不循环；Cooking 等 ownerId 制面板=bagTabs 数组取邻居），
  对 DOM 隐藏零感知——按 D 常落在被藏柜子上。mod 对比上帧 active 下标推断移动方向，
  点**同方向最近可见页签**（=替玩家跳过被藏柜子）；方向未知（首帧/玩家换筛选）才点第一个
  可见页签。盲拽回第一个可见曾是"按 A/D 来回跳跃/无法移动"缺陷的根因。
  向左穿出**整片**被藏柜子区（同方向无可见柜子）时，落点=**DOM 上紧邻柜子区左侧的最近
  可用页签按钮**（leftEdgeTab 运行时通用探测：先在页签容器内走左兄弟链——工作台抽屉
  `#tab-drawer`（官方 tab 1，无 .cabinet-tab 类、不在 cands 里）在这里；到头跳出容器后对
  左兄弟块取内部最右页签按钮——各页背包 pin 槽 `.left-tab-pinned`/`.bag-tab-pinned-slot`）。
  不做按页硬编码；否则被藏柜子屏障会挡死通往抽屉/背包的 A 键路径（工作台抽屉、无人机站
  背包先后实测中招）。弹回 click 前先把 active 类挪到目标上（预高亮）：弹回要走官方链触发
  第二次 BagMsg 整条重建，两次重建间有一帧，预高亮消除页签栏"无高亮"闪帧。
- 观察器降噪（2026-10-15）：body 级 MutationObserver 回调按 records 过滤——只有页签栏
  （list/bar）子树真正被触碰才 applyFrame/refreshDD；物品网格、tooltip 等高频变更直接跳过
  （切页签卡顿的主要放大器）。**必须同时观察 class 属性**（attributeFilter 只放 class、排除
  style——display 改动不自触发）：官方 `renderCabinetTabs` 有 key 短路（ToolTable.html），
  A/D 切页签时 cabinetTabs 内容不变、页面不重建页签 DOM，只由 `syncTabActiveClass` 切
  active 类；childList-only 过滤会漏掉这唯一的变化，弹回失去触发点，玩家停在看不见页签的
  被藏柜子上（2026-10-15 实测回归）。防闪烁铁律不受影响：BagMsg 重建页签 DOM 的 records
  必然命中过滤（target=list），仍在绘制前同步套隐藏。

### C3. 官方标签数据模型（Cecil 取证，2026-10-14，原文）

- 标签库：`Config_FurnitureTag`（ID/TagName/TagName_Local/IconKey/Color/SortPriority/**Dim**/Order/TagDesc），
  `ConfigManager._Config_FurnitureTag_Dict`（`Dictionary<int, Config_FurnitureTag>`，foreach 可用）。
  **Dim 语义**（BackpackUI.js 实证）：4=全部食物 / 1=做到哪一步 / 2=什么食物 / 3=状态 / 0=物资。
- 容器实例标签：`FurnitureTagComponent`（BaseComponent 子类，BaseAgent 组件）——**`TagIds : List<int>`**
  公开属性；存档走 `AgentSave.FurnitureTagIds`；`SetRule/GetRule/IsRuleEmpty` 为游戏自身读写口。
- 组件获取：`BaseAgent.agentComponentDictionary` 是 **`Dictionary<Il2CppSystem.Type, BaseEntity>`**，
  `dict[Il2CppType.From(typeof(FurnitureTagComponent))]` 索引直达后 TryCast——无泛型/枚举坑。
  （BaseEntity 无 GetComponent API；BaseComponent 反有 `ownerInstanceId` 可做 ownerId 映射，备用。）
- 材料架判定：同字典索引 `GameCore.HotUpdate.Battle.Logic.MaterialRackComponent`（存在即材料架）。
- "材料"标签 ID：标签库 IconKey=="material" 的那条（与游戏 JS 侧 TAG_NAME_FALLBACK 同键）。

### C4. 容器枚举（原 ContainerScan，2026-10-17 起并入 CabinetCatalog 单遍扫描）

- 单遍直扫 `AgentManager.agentList`：`TryCast<Furniture>` → 配置查包（`BagId>0`，柜子/冰箱/置物架/
  材料架/床头柜/载具全收）→ 家地图判定（主图严格相等短路，非主图走 `IsHomeMap` 家地图组判定，
  与储藏柜直达同一实证结论：地下室是家地图组另一张图）。
- **宁全勿缺**：筛选语义="不是带该标签的容器就藏页签"，没有页签的容器进了名单也无害；
  反之缺了（如冰箱）会出现"常驻藏不掉"（第二轮实测教训）。不使用储藏柜直达的黑名单——
  那份名单只决定"注入哪些柜子页签"，与筛选无关。（合并后注：非储物功能包除外——五轮教训，
  见 C10 演进五轮与 §2.3。）
- 性能顺序（储藏柜直达同款）：廉价过滤（TryCast+查包）→ 主图短路 → 仅非主图走 IsHomeMap（重）。
- 5s 周期幂等重扫；每容器读 `TagIds` + 材料架标记。

### C5. UI 注入通道（本套件首次打通"往游戏 UI 加东西"，原文）

- 游戏 UI = 一个 **Vuplex 内嵌 Chromium**（`SurvivalLog_Data\Plugins\x86_64\VuplexWebViewChromium`）
  装载 `WebUI\Root.html`，各界面页是 `#iframe-container` 下 iframe；C#→页面数据全部走 Root 的
  case-10 广播 `frame.contentWindow.postMessage({type, data:json字符串})`；页签数据都在 `*_BagMsg`
  （字段名四种：ToolTable=cabinetTabs，烹饪/老鼠笼/酿酒/无人机站=bagTabs，粉碎机/压缩机=cartTabs，
  无人机交易=bagTabsJson 字符串；条目含 ownerId）。
- **mod 入口**：`WebUILayer.canvasWebViewPrefab`（public 属性，CanvasWebViewPrefab）→ `.WebView`
  （IWebView）→ **`ExecuteJavaScript(js[, Action<string>])`**（接口直有，interop 干净）。
  每 5s 幂等重注引导脚本（`window.__SLTF__` 已存在即返回；WebView 崩溃恢复重建后自动重挂），
  数据每周期直推（体量 ~2KB，免维护注入时序）。
- **同源假设已被实测验证成立**（2026-10-14 首轮实测功能正常）：Root 与 iframe 同源，可直访
  contentDocument / 包装 contentWindow.postMessage。探针仍在（`同源探针: OK/XORIGIN` 日志），
  游戏更新后若变跨域会留痕。
- 回调委托：`Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Il2CppSystem.Action<string>>(...)`
  （命名空间无 InteropTypes 后缀；不可用时仅少探针回读日志，功能不受影响）。

### C6. 为什么是 DOM 隐藏而不是数据过滤（关键决策，原文）

- 切页签语义两派：RatCage/Cooking/Brew/DroneHub/TradeUI 发 `SWITCH_BAG {ownerId}`；
  **ToolTable/Shredder/Compressor 发 `TAB_SWITCH {tab: 数组下标}`（C#/JS 共享下标）**。
  过滤下发给 JS 的 tab 数组会让索引制三件套**切错柜子**；C# 侧删状态列表则工作台自动取料
  （GetAllLinkedOwnerIds 遍历 CabinetTabs，属储藏柜直达/官方链路）跟着丢柜子。
- 故 JS **只截读不修改（下发数据）**：包装 postMessage 记住页签数组（ownerId 顺序表），按位置
  映射 DOM；隐藏规则 `display:none` 只作用于"在容器名单(owner map)里且不匹配选中标签"的页签
  按钮——背包等不在名单里的 ownerId 永不隐藏；下标/事件/自动取料全部原样，零错位风险。
  （2026-10-15 七轮起 JS 增补"扣发+伪造切换"：只扣 Root→iframe 的渲染消息、以页面同款事件
  伪造直达——仍不改任何下发的 tabs 数组/下标，数据层决策不变。）
- 位置映射兜底：DOM 候选数=数组长度→偏移 0；=长度-1→偏移 1（pin 背包分离）；对不上则**宁可不藏**。
  无人机交易的 tab 自带 `data-owner` 属性，直接按属性匹配不走位置映射。
- 页签栏选择器（各页 DOM 实证）：ToolTable=`#leftTabsScroll .cabinet-tab`；烹饪/老鼠笼/酿酒/
  无人机站=`#bagTabsScroll .bag-tab`；交易=`.bag-tabs-scroll .bag-tab[data-owner]`；
  粉碎机=`#tabsScroll .left-tab`；压缩机=`#tabs .left-tab`。（温室同粉碎机结构；颜料桶同 bag 族。）

### C7. 下拉框与防闪烁（原文 + 2026-10-17 自绘重做注）

- （v1 原生 select 时代）下拉框插入各页页签栏首位；`select` 本就在官方 clickThrough 交互同步
  清单（webui-core.js），矩形自动上报 Unity，点击穿透原生生效。压缩机 `#tabs` 重建时清
  innerHTML、交易页 Vue 重渲染可能摘除——观察器自动重插（isConnected 检查）。
  （2026-10-17 起为自绘下拉：触发器列容器内 absolute 贴左下 + body 级 popup，见 §2.5；
  clickThrough 走 button/[data-interactive] 通道。）
- **防闪烁铁律**：页面每次 BagMsg 整条重建页签 DOM，任何"防抖后处理"都会让被藏页签闪现
  （80ms 防抖=闪烁根因，实测）；MutationObserver 回调是**微任务、绘制前执行**——必须回调内
  **同步**套 display:none。只改 display（attribute）不会再触发 childList 观察器，无循环。

### C8. 代码结构（合并前原文，仅供对照）

| 文件 | 职责 |
|---|---|
| `CabinetTagFilterPlugin.cs` | 入口：cfg（Filter.Enable）、5s Ticker、WelcomeTip |
| `ContainerScan.cs` | 容器枚举：全带包家具（含冰箱）→ ownerId/标签/材料架标记 |
| `TagFilter.cs` | WebView 注入通道：幂等引导 + 标签数据 JSON + 同源探针 |
| `TagFilterJs.cs` | JS 引导：截读页签数据 + DOM 隐藏 + 下拉框（全量选项/食物汇总） |
| `ModShared\BagTableRw.cs` | 共享源码（ConfigManager/FurnDict，编译进本 dll） |

配置项（com.local.survivallog.cabinettagfilter.cfg）：`Filter.Enable`（默认 true）。

### C9. 已知限制（原文，合并后部分由 §5 取代）

- mod 注入前界面已收到首份 BagMsg 的场景：页签数据要等下一次推送（切页签/操作即触发）才开始隐藏。
- 标签变更（玩家在背包界面改标签）最迟 5s 内同步到筛选（轮询周期）。
- 选中一个没有任何容器匹配的标签时会藏掉全部容器页签（只剩背包）——全量选项语义下的预期行为。
- 同源不成立（探针非 OK）时功能整体静默失效，需换 C# 状态层方案另议。

### C10. 演进史（全部轮次，一条不丢；v1.3.0~v1.3.3 为独立 mod 时期）

- 2026-10-14：诞生（自 CabinetEverywhere 拆分为独立 mod）。三轮迭代：①首版（DOM 隐藏+下拉）；
  ②冰箱纳入筛选/防闪烁/材料架伪标签；③下拉选项全量化（不再按使用裁剪）+ 食物维度（Dim1-4）
  汇总为一个"食物"选项 + 拆分独立。
- 2026-10-15：修复"按 A/D 切页签来回跳跃/无法移动"——根因是 mod 把官方步进（不感知隐藏）
  切到的被藏柜子盲拽回第一个可见页签，与步进互相拉扯；改为方向感知弹回（见 C2）。
- 2026-10-15（二轮）：①修复"A 键到不了工作台抽屉"——第一个可见柜子左侧的被藏柜子形成屏障，
  弹回只能在柜子区里打转；向左穿出被藏区时改点 edges（抽屉→背包，官方 tab 1→0 序）。
  ②弹回预高亮消除两次 BagMsg 重建间的页签栏闪帧；③观察器按 records 过滤降噪（见 C2）。
- 2026-10-15（三轮）：修二轮③引入的回归"能移到看不见页签的被藏柜子"——官方
  renderCabinetTabs 有 key 短路，切页签只 toggle active 类不重建 DOM；childList-only 过滤
  把弹回的唯一触发点滤没了。observer 补 attributes+attributeFilter(class)（见 C2）。
- 2026-10-15（四轮）：A/D 到头弹回原地时冻结内容区一拍——第一次 BagMsg 已把被藏柜子的
  物品渲染进内容区，弹回的第二次 BagMsg 要等 Unity 往返，中间帧会闪现被藏柜子内容（实测
  "最右侧再按 D 闪下一个柜子"）。冻结让中间帧内容空白（页签栏预高亮在），玩家看到的
  是"按了没变化"=到头的正确反馈；下一批 DOM 变化（二次渲染）即解冻，250ms 超时兜底。
  仅作用于"弹回原地"（目标=上一个 active 可见柜）；正常跳过/edges 落点是真实切换不冻。
- 2026-10-15（五轮）：修复"无人机交易界面向左到中控台卡住闪一下"——中控台挂无人机
  货舱（BagId 1008）被"宁全勿缺"扫描误收进筛选名单、无匹配标签页签被藏，A 切过去即被
  弹回。ContainerScan 补非储物功能包黑名单（与储藏柜直达 ExcludeBagIds 默认名单同源：
  无人机/炉具/老鼠笼/粉碎机/酿酒桶/门窗床等），功能容器页签永不参与筛选。
- 2026-10-15（六轮）：修复"无人机站（调度机队）向左到不了背包"——同二轮抽屉屏障，但
  边界落点是 pin 背包（#bagTabPinned 静态分离，不在 cands）。把二轮的 ToolTable 硬编码
  edges 改为 leftEdgeTab 运行时通用探测（沿 DOM 向左找最近可用页签按钮，.left-tab/.bag-tab
  类判定），全部界面一次覆盖，不再按页补丁。
- 2026-10-15（七轮）：根治"A/D 到头闪一下"——四轮的冻结只是把闪内容变闪空白。改为
  **消息层扣发+伪造切换**：wrapRelay 截读时发现 BagMsg 的 active 字段落在被藏柜子上
  （各页字段实证：tt=activeLeftTab、bag=bagOwnerId、trade=bagOwnerKey、cart=activeTab）
  就**扣下不放行**（页面完全不动=零中间帧），复用 pickBounceTarget 算出弹回目标，以
  **页面同款事件**（TAB_SWITCH/SWITCH_BAG，sourcePageId=iframe id——Root 的
  resolveSourceId claimed 分支实证）从 Root 帧伪造发给 Unity 直达正确柜子，其回包正常
  放行；300ms 超时放行原消息=降级为 DOM 弹回（四/二轮逻辑保留为兜底）。伪造事件与玩家
  点击页签走完全相同的官方链。
- 2026-10-15（八轮）：交易页暂禁扣发止血（七轮卡死）+ dbg 调试事件流（JS 队列 + C# 每 5s
  回读打日志：HOLD/FORGE/RELEASE/DROP-stale）。
- 2026-10-15（九轮）：交易页被动实验（不扣消息只发伪造+记响应）——日志实锤**伪造完全生效**
  （回包 +32~52ms 到达且切到目标），同时定位七轮卡死根因：**回包消息只带 active 字段不带
  页签数组**（ReactiveProperty 独立推送），七轮的 pending 清理依赖 extractTabs 命中（要 tabs
  字段）→ 回包被无视 → 被扣旧消息 300ms 超时乱序放行 → 页面与 C# 状态错位（卡死）。
  实验版偶发"双高亮/无法移动"=实验特有的双通道竞争（弹回 click+伪造同时跑），恢复扣发后自愈。
- 2026-10-15（十轮）：修复 pending 清理——任何 *_BagMsg 类型消息（isBag 按 type 判定）
  都视为状态已前进即刻清扣发；交易页恢复扣发（零闪烁覆盖全部界面），实验代码移除。
- 2026-10-16（十一轮）：修复十轮后交易页仍卡死——forgeSwitch 的 trade 分支误用位置映射
  `arr[j]` 取柜号（数组首位是 pin 背包而 cands 不含 pin，恒错位 1）→ 伪造切到**错误柜子**，
  错柜也被藏则回包再命中拦截→循环伪造=消息风暴卡死。改直读目标元素 `data-owner` 属性
  （零错位）；trade 的 edge 落点（pin 背包按钮自带 data-owner）同修。教训：attr 制界面
  （trade）一切柜号必须读元素属性，位置映射只属于位置制（tt/bag/cart）。
- 2026-10-16（十二轮）：修复"无人机站（调度机队）到头闪烁"——bag 族伪造的 ownerId 发了
  **字符串**（从 trade 沿用），而 bag 族原生发**数字**（Cooking/DroneHub 页实证
  `UnitySendEvent('SWITCH_BAG', { ownerId: ownerId })` 数字直传），C# 端丢弃字符串解析
  → 伪造从未生效 → 被藏柜状态高频推送每条被扣、偶有撑到 300ms 超时放行=闪烁（dbg 日志
  HOLD→FORGE→HOLD 同柜循环实锤）。改 `parseInt(...,10)` 发数字（含 edge 的 pin arr[0]）。
  **铁律：伪造事件的字段类型必须逐页照抄原生 JS 的发送代码（trade=字符串、bag=数字），
  勿跨族沿用。**
- 2026-10-16（十三轮）：消灭到头的最后残闪——伪造生效后回包 active=当前柜（与画面一致），
  但 bag 族页面无 key 短路、收到消息就**整条重建**页签+网格 → 状态没变也白闪一帧。
  修法=**回声丢弃（skipEcho）**：到头弹回（bounced）的伪造目标即画面现状，窗口内同 active
  消息全部丢弃；画面纹丝不动、C# 已同步到位；真实切换（active 变化）不匹配即放行。
- 2026-10-16（十四轮）：skipEcho 改**窗口式**（250ms 内所有同 active 回声持续丢弃）——一次
  切换 C# 推多条消息（字段独立推送），只丢第一条的话第二条照样整条重建闪（SKIP-echo 命中
  后仍闪的实锤）。
- 2026-10-16（十五轮）：抓到间歇闪的最后一因——**A/D 步进只改 active，C# 只推 active-only
  轻量消息（不带页签数组）**，而扣发入口要求消息带 tabs 才判定 → 轻量消息全部漏过直放
  =渲染被藏柜+DOM 弹回=闪，且 dbg 零记录（时带 tabs 时不带的整条/轻量消息交替，解释
  闪的间歇性）。修法：消息没带 tabs 时用内存缓存 st.tabs 补判，轻量消息同样走扣发。
- 2026-10-16（v1.3.2 发布事故修复，v1.3.3）：①v1.3.2 发版清理调试代码时误删 6 个核心函数
  （页签数据解析/筛选判定等）→ 安装后进游戏存档列表为空——全部恢复，发版流程加函数完整性
  对账；②"首次打开调度机队筛选下拉出现两个"——界面首次加载的初始化竞态（重载会留下旧
  初始化流程插出重复下拉），界面 load 时取消还在轮询的旧 init 链 + 插入前做文档内唯一性
  清理（querySelectorAll('.sltf-dd-btn, .sltf-dd-pop') 先清再插）。
- 2026-10-16（十七轮）：**hasActive 按内容判定**——存在 type 不含 BagMsg、但 data 里带
  『当前柜子』字段的轻量消息（漏过扣发直接渲染被藏柜=玩家看到被过滤柜子闪现，隐身模式
  日志实锤：闪的时刻 HOLD/PROBE 全无记录）。凡携带 bagOwnerId/bagOwnerKey/activeLeftTab/
  activeTab 任一字段的消息一律纳入扣发判定（即附录 A 对照的 hasActive 清单）。同时**冻结
  内容区扩展到全部弹回场景**（此前仅 bounced）：消息层拦截失效时 DOM 弹回是唯一防线，
  冻结把『闪被藏柜内容』降级为『空白一拍回到原柜』。
- 2026-10-16（十八轮）：**detectC 族别判定顺序**——DroneHub/Cooking/RatCage/Brew 的页签
  容器有 id=bagTabsScroll（bag 族，字段 bagOwnerId），必须**先于** trade 分支判定：两者的
  容器 class 同名（bag-tabs-scroll），若 trade 先判会把 DroneHub 误判成 trade、读错字段名
  （bagOwnerKey）全部静默放行=漏网闪（misB 日志实锤 frame=DroneHub type=WebUI_DroneHub_BagMsg）。
  TradeUI 无此 id 落回 trade。
- 2026-10-17（合并系列）：CabinetTagFilter 并回 CabinetEverywhere（双 Ticker 合一、容器扫描
  合一）；JS 迁内嵌资源 tagfilter.page.js（verbatim 引号坑根治）；数据契约 v3 + 场景视图 +
  自绘下拉 + 颜料桶 PollDye + 按界面记忆（正文 §2、§6）。


## 11. 燃油发电机柜子页签（bagtabs 装配模式，2026-11-07）

spec=docs/superpowers/specs/2026-11-06-fuelgen-cabinet-tabs-design.md（视觉基准=原型 v6）；计划=docs/superpowers/plans/2026-11-07-fuelgen-cabinet-tabs.md。

- **为什么不用白名单/页签注入**：`Ac_FuelGenerator_Open` 只带 BagList（粉碎机的 `CabinetBags/CabinetConfigIds` 消费方不存在），State 无 BagTabs、页面无页签区——官方机制到不了此页（spec §3 实证）。
- **做法**：FuelGenerator 进 RailData 场景表（family 'fg'）复用 CERail 数据推送+drain 命令通道；railui.page.js 新增 bagtabs 装配（SCENES.host=null 不替换宿主/无侧栏壳）：官方左背包面板内装 #srfgTabs（背包 pinned+燃料标签[1013]柜+‹›滚动+A/D 双绑去重）、#srfgBody（mod 柜格复用官方 .grid-container/.item/.is-fuel 类）、#srfgWarn（官方 warning-box 同款观感）、#srfgFoot（仅一键整理）。面板宽锁死官方 12 列格宽、高=右 .gen-panel 自然高，格区内部滚动。
- **作者底线**：右侧发电机面板零改动；官方左面板 DOM 只隐藏不 detach（#backpackGrid 柜页签 display:none、title/info-bar/hint 由 .srfg-on 类隐藏）；无燃料柜时 mod DOM 全拆=原版。
- **feed 命令（两跳）**：`{op:"feed",owner,item}` → C# 权威校验（物品级 Config_Item.Burnable/FuelItems 容量）→ 柜→背包（TryQuickMoveItems）→ 按 ItemConfigId 重解析叠并目标 → `Ac_FuelGenerator_FuelAdd.SendAction` 官方动作重放 → RefreshBag+ForceRepublish。拒绝四路 notfuel/full/bagfull/noitem 经 ctx.feedFail 一次性回执，JS 弹 mod 警示条。
- **icfg 本页尾列**：ctx.page=="FuelGenerator" 时 icfg 行尾加 [burnable,burnValue]（其他 12 页形状不变；禁止按 Category 推导）。
- **cfg**：[Access] EnableFuelGen（默认 true，对称拆装）+ [Scenario] View_FuelGenerator（默认 Fuel）。
- **教训（bagtabs 装配纪律）**：①观察器写循环必须用"签名守卫"（innerHTML 串比较与 active 类修正永不相等=59 万写/秒自激环、渲染器暴毙）；②拆除态重建门（无燃料柜时 ensureBagtabs 不得再建，否则拆建乒乓）；③同值写守卫（className/style/hidden 写前比对）。
- **暖炉同构扩页（2026-11-07 暖炉移植批，bagtabs 族第二页）**：游戏侧 State_Web_Heater/Ac_Heater_*/Heater.html 与燃油发电机逐件镜像（BagOwnerId 同 ReactiveProperty<long>）——mod 侧零新机制：C# SceneDef/HeaterState/RefreshActivePage/ResolveBagOwner（CtnGuard 同款）/ctx.heaterOn/ScenarioViewOf 六处查表扩页，OpSwitchBag/OpFeed 按 ActivePage 派发（Ac_Heater_RefreshBag/Ac_Heater_FuelAdd）；JS SCENES.Heater + BAGTABS 页描述符（宿主选择器 .heater-system/.heater-panel、cfg 门 heaterOn、满员文案炉膛已满）；CSS 零改动。cfg=[Access] EnableHeater（独立开关）+[Scenario] View_Heater（默认 Fuel）。harness-heater 54/54（fuelgen 孪生）。

## 12. 背包/柜子高度修改（Bag Height Engine，2026-11-07）

spec=docs/superpowers/specs/2026-11-07-bag-height-design.md；计划=docs/superpowers/plans/2026-11-07-bag-height.md。

- **24 包高度逐包可调**（背包链 9 统一/置物架四档+工具柜/冰箱四包/载具三包逐包/抽屉链
  H·H+1·H+2），15 个 [Rail] 键全进 ModCenter 面板，默认 0=恢复原生（会话首见原生高缓存）；
  MaxHeight=50 逐档夹。宽度退役恒 12（UniformBagWidth 键删，常量 RailUi.UniformWidth；
  24 包并进宽度目标集，载具 1021/1022 首收 12）。
- **缩高掉落 ShrinkDrop**：越界物品（BagPos.y+ItemSize.y>目标高）经官方
  SpawnGroundLootItem+RemoveItem 掉落玩家脚下（保鲜随身/进存档/零直接写 Data_Item）；
  实例源=合成 owner 常量（WorkbenchDrawerConfig.DrawerOwnerId、VehicleConfig.TrunkOwnerId/
  BoxOwnerId·BoxOwnerId2——DoorBoxBagId=1023 运行时指派实锤）+agentList 全图家具（当前图
  掉落、他图留包=到场整理找回）；先掉后缩、生成失败本轮放弃下轮重试。
- **立即生效链（硬验收：不变形/闪烁/延迟）**：SettingChanged→RailUi.SizeDirty→Tick 帧级
  消费；写后=RefreshActivePage（Ra_RefreshBag 官方页重建）+BackpackUI 补
  Ac_Item_RefreshAllBagViews+RecomputeCaps/ForceRepublish（RefreshMeta 顺序翻转：先 SizeEngine
  后 cap 重算，rev 含 Cap 实证）；JS 零改动（rows=ceil(cap/cols) 现算+srBody 纵向滚动）。
- 名单与排除全集（86 包归类/柜子1-2-3 摘除缘由/材料架宽高全原生）见 spec §4；
  harness=harness-height.cjs（12/12）。

### 12.1 材料架高度（2026-11-12 作者令开禁，spec §4.3「宽高全原生」据此修订）

- **行数=包高实锤**：`MaterialRackRowBuilder.GetRackBagSize`（il2cpp 反汇编，RVA 0x2C61360）=
  Get_Config_Furniture(205).BagId → Get_Config_Bag(110009).Size → `Size[0]=rowLength(20)`/
  `Size[1]=rowCount(12)` **实时直读表**；`BuildRows` 物品行/锁定行后**空行垫底补齐到 rowCount**
  （尾部循环 sub r15d, count；jle 跳过）。110009 仅家具 205 引用（Config_Furniture 全表交叉），
  零共包。行渲染纯数据驱动（webui-rackrows.js render 签名重建、行高恒 ROW_H 52+gap 4）。
- **改动**：HeightByBag 收 `Height_110009`（默认 0=原生 12，MaxHeight 夹/缩高走 ShrinkDrop/
  SettingChanged 帧级/读档 SizeGuard 全继承）；宽度段 `bagId != RackBagId` 跳过——宽 20=
  每行可放件数（cap=20÷材料宽），统一 12=砍容量，**不进宽度目标集**；守卫缓存记 [20,H]
  （高度段 else 分支用 size[0] 现值，SizeGuardFrame 写回不误改宽）。
- **防变形**（硬验收）：官方面板 MaterialRack.html 按原生 12 行×864 视口设计、`#rackBody` 无
  滚动——行数>~14 时 createViewportFit 整页 zoom&lt;1 缩小=变形；railui.css 末段注入
  `#rackBody{max-height:668px;overflow-y:auto}`（668=12×52+11×4 原生包络：≤12 行零滚动条
  零视觉差，>12 行出 8px 滚动条；行宽 440<460-8 无横向挤压）。其余五处共用行视图的页签
  （ToolTable/Shredder/DroneHub/TradeUI/GreenhouseBuild）官方自带 overflow-y:auto，天然不变形。
  即时刷新链现成：RefreshActivePage case "MaterialRack"→Ac_MaterialRack_RefreshBag。

## 13. 负重改写（BagBurden，2026-11-07——背包负重调整新增 + 原独立 mod CabinetBurden 并回）

- **[Burden] 两键**：`BackpackBurden`（公斤，0=官方原值，0~1000，写表=kg×1000；9 个可穿背包
  BackpackBagIds 统一，天赋 GetMaxBurden 加成照常独立叠加）+ `CabinetUnburden`（true=家具
  储物包 Burden 清零/false=写回原生；默认排除 BagId 3 购物车/4 轿车——载具包走背包装备体系，
  CabinetBurden 原默认内置不出键）。
- **单位口径实证**：Config_Bag.Burden 为 int，内部单位=克（原生背包 9600/12000/12480 =
  9.6/12/12.5kg）；前端 BackpackUI/Trade 直接 fmtWeight（1 位小数）+「 Kg」，不做换算——
  面板/配置的 kg 值 ×1000 写表即此口径（CabinetBurden 旧 ×1000 倍率方案「超大数字」教训
  反证同源）。
- **机制随迁（CabinetBurden DESIGN 2026-10-11/10-24 反汇编实证）**：Config_Furniture 无负重
  字段，家具负重唯一来源=Config_Bag.Burden；BagComponent.OnInit 快照 → 改表后需重进存档
  才对已存在容器/已穿背包生效（新放家具立即生效）；清零=官方无负重分支（CanAddWeight 首步
  GetMaxBurden()<=0 恒可放入；负重条与家具详情行 v-if max>0 整行不渲染）。全家具表仅 10 包
  原生带负重（1001/1002/1003/1050/10009/115003/1008/1060/1014/1009）。
- **幂等结构（旧倍数版翻车教训随迁）**：进程内首读值>0 入 Orig 册，**入册先于一切跳过**——
  写 0 后下一轮不得被 raw<=0 跳过吞掉还原路径；原生 Burden=0 的包（冰箱/置物架等）不入册、
  永不接管。实现在 BagBurden.cs（BagTable 原语：Cm/BagDict/FurnDict/Name）。
- **接线**：AccessTicker 5s 慢拍新步骤 1.5（幂等直写）；General.Enabled=false →
  BagBurden.SyncDisabled 对称还原（幂等降载：还原一遍后空转，SlowTick 重新接管时再武装）；
  两键 SettingChanged→Rerun（5s 内改表）。
- **退役对账（作者令 2026-11-07）**：BackpackExpand（背包宽高+负重）/CabinetSize（柜子宽高）/
  CabinetBurden（柜子负重）三 mod 同批从套件退役——宽高归宿=§12 高度批（宽度恒 12 定案），
  负重归宿=本节；旧 dll 同写 Config_Bag.Size/Burden 会互相覆盖，双 README 升级提示先卸载旧件。

## 14. 竖版全局物品栏 glist（2026-11-08 v1.9.0；先行=DyePanel+Heater，交易点待定）

设计 spec：docs/superpowers/specs/2026-11-07-global-storage-list-design.md（含 v1→v4 决策史与被否
选项）；UI 规格=UI-SPEC §0b-glist；实施计划=docs/superpowers/plans/2026-11-07-global-storage-list-v190.md。

- **形态**：两页左背包区的列表形态（与 rail 壳/bagtabs 共存；格子态=现行视图原样+右上浮动☰）。
  数据零新管道——契约 v4 本就每页推全屋快照（bag+全部白名单柜 items + icfg 尾列 burnValue/pig +
  ctx.dyePal），glist 只做显示层聚合。
- **装配**（railui.page.js glist 段）：`GLIST` 页描述符驱动 `glistFrame{Build→Apply→Render→Pump}`；
  ensureMountedFrame 三挂点 + setData 尾 glistSettle。宿主=Heater 官方左面板首子 / DyePanel #srp 首子；
  列表态隐宿主其余子元素（expando 存原值，拆净逐字还原）。
- **行三键**：悬停 #srgTip / 左键 #srgDetail / 右键=官方口径移 1 件（Heater=feed 既有两跳；Dye=bag
  源 core.UnitySendEvent('ITEM_CLICK',{rightClick:true}) 直回放，柜源 take{all:false}+GLPEND 推送
  落包后回放）——§0-4 红线条款随本批修订（列表行三键语义）。
- **防自激新证**：innerHTML 读回=序列化形态≠字面量，图标守卫必须 expando（__srgIcon）比对——
  直接比较=childList 观察器微任务风暴=渲染进程猝死（harness B4 写计数断言钉死）。
- **C#**：Access.EnableGlistDye/EnableGlistHeater（SettingChanged 慢道）+ ctx.glistOn 页条件字段
  （DyePanel 挂 EnableDye、Heater 挂 EnableHeater 联动；heaterOn 先例）；零新命令。
- **验证**：harness-glist 80 断言全绿；维护中十套件回归绿；mount/regression/store-all/tidy 四套件
  主基线既有红（26/3/3/8）逐套持平零回归（基线工作树对账 2026-11-08）。

## 15. 烹饪界面改造 CookingFx（2026-11-15 批1+批2；批3 另案）

设计 spec：docs/superpowers/specs/2026-11-15-cooking-recipe-fx-design.md（含反汇编级取证与
批改史）；实施计划=docs/superpowers/plans/2026-11-15-cookingfx-batch12.md；原型与断言床=
design-proto/cookfx/（harness 引 shipping 源，Playwright 14 断言）。

- **批1 菜谱排序 chips**：菜谱书头部 `默认|饱腹|心态|精力|生命`；排序=DOM 节点稳定重排
  （数值降序→同值菜谱 ID 升序→无键垫底→craftLocked 垫尾），"默认"按官方序快照还原，
  选择记忆 localStorage `cefx_sort_v1`。三条重排硬约束（原型实测定版）：观察器自触发环
  防线（重入门卫+序未变零操作）、`applying` 经 queueMicrotask 复位（防官方序快照被自身
  移动污染）、验收断言必须让观察器微任务先跑（同步读是重挂前假象）。
- **批2 这一锅区间 chips**：已知菜谱（Level===2）行内 `图标+min~max`（单值收敛、全 0 维
  隐藏）。精确配方=4 档产物配置区间（档内精确）；标签配方=Σ食材×tier 系数括号×品质系数
  两端（角点 min/max 负值安全）+vd2/3 取产物 4 档。图标=官方原生字形（运行时读
  `State_Web_CoreUI1.AttrList` 的 AttrIcon 随包下发；缺=内联 SVG 回退）。
- **通道**：`CookingFx.cs` 探活状态机（TagFilter 同款）注 `cookingfx.page.js`（Root 执行，
  Cooking iframe 同源 contentDocument 装配）；`setRecipes`（静态表一次）/`setIcons`/
  `setPred`（0.5s 轮询、同串免重推）；门=`[CookingFx] Enable`+烹饪 UI 活跃（全关零开销）。
  纯变换=CookingFxData（tools/cookfx-math-test 31 断言）；区间公式=CookingFxMath 同源。
- **工程防线**：design-proto 自本批起含 .cs spike——主 csproj `Compile Remove="design-proto/**"`
  （否则被 **/*.cs 全局 glob 吞入→CS0579 特性重复，实锤一次）；ObservableList interop
  foreach 不可用走索引器（TabInjector 同款）。
- **待实机校准（spec §6 T0）**：SEL 实机选择器（cookingfx.page.js 注释留校准点）、
  GlobalSetting 四系数实值与 tier→High/Mid/Low 映射（现用括号区间）、baseBonus 键名（现
  v1=0）、AttrIcon 字形实值 log。批3（可见集对齐/hook）另出计划。
