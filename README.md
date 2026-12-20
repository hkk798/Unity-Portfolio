# Unity 游戏客户端与实时渲染作品集

两个项目分别展示 2D 游戏客户端开发和 Unity 6 自定义渲染。建议先看 27 秒的首领战，再对照 [攻击判定](Sprout/Scripts/04_View/BossController.cs) 和 [预警网格](Sprout/Scripts/04_View/BossWarning.cs)。

## 《芽团枪手》实机演示

| 视频 | 时长 | 可以观察的细节 |
| --- | ---: | --- |
| [三关首领战](Videos/BossShowcase.mp4) | 27 秒 | 圆环安全区、冲撞方向、弹道预告和半血强化 |
| [强化卡动效](Videos/AugmentOpticsPreview.mp4) | 12 秒 | 银色、金色、棱彩三种品质的出场与选中效果 |
| [装备与技能联动](Videos/RelicShowcase.mp4) | 18 秒 | 连锁攻击、分裂弹、免死和技能强化 |

录像来自 Unity Play Mode，在受控条件下展示指定机制，无声。若文件页没有播放器，请使用下载按钮查看 MP4。

## 芽团枪手

Unity 2022.3，C#，uGUI，HLSL。玩家通过击杀获得经验和金币，在三选一强化与装备购买之间搭配流派，挑战三个拥有不同技能的关底首领。

### 一次升级如何改变下一次攻击

1. [GameBootstrap](Sprout/Scripts/05_Bootstrap/GameBootstrap.cs) 组装角色、战斗和成长系统。[LevelSystem](Sprout/Scripts/03_System/LevelSystem.cs) 在跨越经验阈值时发布升级事件。
2. [UIManager](Sprout/Scripts/ui/framework/UIManager.cs) 缓存面板并管理暂停计数。[AugmentPanelView](Sprout/Scripts/ui/view/manager/AugmentPanelView.cs) 将连续升级排队，选中后锁定输入，防止双击重复领取。
3. 选择棱镜强化后，[PlayerMoveView](Sprout/Scripts/04_View/PlayerMoveView.cs) 将三束射击扩展为五束。对每个目标只按最短距离判定一次。[RelicSystem](Sprout/Scripts/03_System/RelicSystem.cs) 根据已装备的被动和强化决定连锁跳数。

### 三个实现细节

- **复用后的目标身份**　[追踪弹](Sprout/Scripts/04_View/Projectile.cs) 保存发射时的目标模型引用，防止旧弹追向复用同一 GameObject 的新怪物。
- **预警与伤害一致性**　[首领状态机](Sprout/Scripts/04_View/BossController.cs) 在蓄力开始时固定攻击区域，预警与判定共享几何参数。冲撞逐帧扫掠并限制同一次攻击的重复命中。
- **选卡动效重构**　从多层 Image 与 DOTween 演进到 [自定义 Graphic](Sprout/Scripts/ui/view/Animator/AugmentEmitterGraphic.cs)。按卡片生成粒子网格，使用 UV1 向 [Shader](Sprout/Shaders/AugmentCardLight.shader) 传入类型和生命周期。[播放控制器](Sprout/Scripts/ui/view/Animator/AugmentCardsShowAnimator.cs) 使用未缩放时间，兼容分支仍保留旧实现。

### 验证方法

开发中用 Codex 辅助编写战斗逻辑和测试脚本，通过源码检查、规则测试与 Play Mode 对局验证。原工程包含 [56 个 NUnit 用例](Sprout/Tests)，包括圆环边界、冲撞端点以及有效伤害归因。调参后用 [自动对战脚本](Sprout/Validation/BalanceDriver.cs) 复测 2,700 局，覆盖 3 关、3 档难度、3 种操作策略、5 种购买路线和 20 个种子。模拟用于比较配置，不能推断真人通关率。

## 彩窗体积光

Unity 6，URP 17，RenderGraph，HLSL。空气采样点没有玻璃 UV，如何知道穿过玻璃的光是什么颜色？从主光源视角先渲染一张透射率图，雾中采样点和地面像素就能查询同一份数据。

- [透射图生成](StainedGlass/Window/WindowTransmittanceFeature.cs) 与 [玻璃着色](StainedGlass/Window/WindowTransmittance.shader) 负责光源正交投影，RGB 存预乘透射颜色，Alpha 存透光率。
- [渲染通道](StainedGlass/VolumeLight/VolumeLightRenderPass.cs) 组织散射、深度、双边模糊、时域滤波与合成，交替读写两张历史纹理。
- [体积光 Shader](StainedGlass/VolumeLight/CustomVolumeLight.shader) 实现深度重建、视线步进与重投影，用深度差和邻域夹紧限制历史颜色。

[阅读知乎文章，了解彩窗体积光的实现思路](https://zhuanlan.zhihu.com/p/2093084279387468135)

## 源码范围

本仓库供代码评阅，未包含可运行的完整 Unity 工程。场景、预制体、贴图、字体、音频、提取数据、特效轨道及第三方插件均未随源码分发。视频展示原工程的运行效果，包含第三方视觉素材。部分源码依赖 TextMesh Pro、DOTween 或 URP。Validation 目录的批处理脚本依赖原测试工程，部分会自动退出编辑器。
