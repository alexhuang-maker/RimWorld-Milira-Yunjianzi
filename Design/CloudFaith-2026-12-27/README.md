# 云中道 · 2026 年 12 月 27 日开发交接

[完整开发对话](Conversation.md) · [本次代码 b89c67b](https://github.com/alexhuang-maker/RimWorld-Milira-Yunjianzi/commit/b89c67bbd98d8436f31d4f8dbcdef21fbb22565c) · [玩法说明](../../README.md#云中道统) · [最初的截图](images/original-question.png)

**当前版本已经可以直接玩。** 紫府后铺设「听雨地纹 · 云鹤团花」，在「云中道统」取名开宗。现行版固定两个原创模因，第一轮截图里的三个原版宗旨选项已撤下。旧档已开宗的道统会沿用名号、职位、香火和外派名册。

| 开宗立教 | 文化与戒律 |
| --- | --- |
| [![白鹤徽记与开宗页](images/founding.png)](images/founding.png) | [![云中道详情](images/details.png)](images/details.png) |
| [本地信众名册](images/roster.png) · [在外门人](images/away.png) | [香火祈愿](images/prayers.png) · [两轮讨论](Conversation.md) |

## 换电脑继续

只看设定与截图，直接打开[开发对话](Conversation.md)即可。要改代码，可在开发目录里克隆仓库。已有副本可在本地改动保存好后切到 `main`，用 `git pull --ff-only` 更新。

```powershell
git clone https://github.com/alexhuang-maker/RimWorld-Milira-Yunjianzi.git
Set-Location RimWorld-Milira-Yunjianzi
```

- 仓库根目录就是模组。当前仅支持 RimWorld 1.7，依赖见 [About.xml](../../About/About.xml)。正式 DLL 已随仓库提交。想进游戏看效果，将 `About`、`1.7`、`Content`、`WeaponTweakData` 和 `LoadFolders.xml` 放进同一个独立模组目录，避免同时启用两个副本。
- 修改 C# 时使用 .NET 10 SDK。默认 Steam 路径与依赖见 [RimWorld.Build.props](../../Tools/RimWorld.Build.props)。Steam 库位置不同可在构建命令末尾追加 `-p:RimWorldDir="游戏目录"` 和 `-p:WorkshopDir="创意工坊的 294100 目录"`。单独的面部动画兼容项目还需相应依赖。
- 此次同步包含代码、模组资源、对话和测试记录。游戏本体、创意工坊依赖、个人存档和本机测试副本不在仓库里。

```powershell
dotnet build ./Source/YunjianziCultivation.csproj -c Release -p:RimWorldVersion=1.7 -p:PracticeAudit=false -p:YunjianziAudit=false
```

## 从哪里改

| 想改的内容 | 文件与入口 |
| --- | --- |
| 两个模因的倍率、强制戒律、圣物设定 | [文化定义](../../1.7/Defs/Yunjianzi_CloudDoctrine.xml) · [尸体观念补丁](../../1.7/Patches/Yunjianzi_CloudDoctrine.xml) · [三枚图标](../../Content/Textures/Yunjianzi/UI/Faith) |
| 开宗、任职、讲道、每日香火 | [CloudFaith.cs](../../Source/CloudFaith.cs) 中的 `Draft`、`Found`、`Daily` 与 `GameComponentTick` |
| 改旧档的文化、圣兽或圣物 | [CloudDoctrine.cs](../../Source/CloudDoctrine.cs) 中的 `LoadedGame`、`CurrentDoctrine` 和 `SetDoctrine`。改已开宗存档的戒律或圣物清单时需考虑迁移，保留原文化对象和正在进行的圣物任务 |
| 管理窗口、祈愿价格和显示 | [CloudFaithWindow.cs](../../Source/CloudFaithWindow.cs) · [CloudPrayers.cs](../../Source/CloudPrayers.cs) · 回灵扣费在 [CloudFaith.cs](../../Source/CloudFaith.cs) 的 `Restore` |
| 改外派周期、产量、额外掉落或来信 | [CloudMissions.cs](../../Source/CloudMissions.cs) 中的 `Days`、`Yield`、`Deliver` · [CloudDispatchLetter.cs](../../Source/CloudDispatchLetter.cs) 中的 `Send` 和 `Resolve` |
| 洗死忠、改信 | [SpringBelief.cs](../../Source/SpringBelief.cs) 中的 `WashCost`、`ConvertCost`、`Chance` 与 `Power` |
| 闭关护法、强行出关、修行估时 | [YunjianziBreakthrough.cs](../../Source/YunjianziBreakthrough.cs) · [PracticeForecast.cs](../../Source/PracticeForecast.cs) · [CloudPrayers.cs](../../Source/CloudPrayers.cs) |

## 下一轮可以从三个取舍开始

以下是供讨论的例子，代码仍按本次设定运行。

1. **留在家里，还是出山？** 普通虔信者留家每日贡献 1 香火。紫府外派五天一趟，基础回报为 3 香火和定向物资。金丹可选四天一趟的布道，收成按七成预算计算，基础 4 香火再加 12。化神探遗迹三天一趟，收成按七成预算计算并保证额外珍物。首趟有互动来信，此后有 40% 概率触发，同一门人有未处理来信时不重复发信。
2. **香火够不够用？** 假设一名虔信传道者、三名留家虔信门人，每天共得 6 点。若从零开始且没有其他收支，攒够结丹护法需要 4 天，化神需要 10 天。持有三件圣物后每日再得 6 点，分别缩至 2 天和 5 天。现行护法可选，入定扣费，耗时缩短三分之一。强行出关时，有护法保留九成修为，无护法保留五成。
3. **严苛戒律的边界在哪里？** 「仁善 · 必须」固定。原版 `Corpses_DontCare` 同时涵盖敌我尸体，保留亲友死亡的独立心情影响。若只想豁免敌尸，这是下一步要单独设计的差异。甘霖济伤目前也治疗囚犯，涤心泉只解除死忠，招募仍要另行处理。

## 验证记录

本次使用 RimWorld 1.7.5041 隔离测试。下表是各次运行的通过记录，前后两版覆盖部分相同场景。

| 阶段 | 测试输出 | 重点 |
| --- | --- | --- |
| 初版 | [道统 36 项](checks/first-faith.txt) · [陈设 82 项](checks/first-shrine.txt) | 外派存读档、空投、召回、团花的神龛兼容 |
| 当前 | [道统 75 项](checks/doctrine.txt) · [普通闭关等回归 35 项](checks/escape.txt) | 旧档迁移、模因加成、圣物收益、护法扣费、休整并用与出关保留量 |

[道统测试](../../Tools/RimWorld17Checks/PracticeFaith.cs) 与 [出关测试](../../Tools/RimWorld17Checks/PracticeEscape.cs) 通过 [测试入口](../../Tools/RimWorld17Checks/PracticeRuntime.cs) 运行。旧档迁移检查使用本地的 `LegacyFaith.rws` 样本，缺少该样本会跳过该项。复测时注意隔离副本需要游戏原有的 `Assets.zip`，早期启动报错的处理过程见[对话记录](Conversation.md#测试副本启动失败)。
