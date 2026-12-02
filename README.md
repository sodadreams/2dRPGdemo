# <游戏名> · Unity 2D 动作 Demo

**一句话**：一个人用 Unity 6 做的 2D 横版动作游戏 —— 砍、挡、闪、放大招，从进入战斗到死亡重开全流程可玩。

**[🎬 看 60 秒演示视频](https://b23.tv/8oGgZ8G)** ｜ **[⬇️ 下载试玩](https://github.com/sodadreams/demo/releases/latest)** ｜ **[📐 设计文档](Assets/Script/ARCHITECTURE.md)**

<!-- TODO 1: <游戏名> 换成你定的英文名，和 Unity 里的 Product Name 保持一致 -->

<!-- TODO 2: 做好 GIF（10~15 秒，宽 960）放到 docs/preview.gif，然后去掉下面这行的注释 -->
<!-- ![演示 GIF](docs/preview.gif) -->

---

## 30 秒速览

| | |
|---|---|
| **类型** | 2D 横版动作（近战连击 + 格挡闪避 + 技能） |
| **引擎** | Unity 6（6000.0.61f1）、URP 2D |
| **语言** | C#（69 个脚本，约 5100 行） |
| **输入** | Unity Input System（键鼠） |
| **平台** | Windows 64 位，免安装，双击即玩 |
| **完成度** | 完整战斗场景：连击、格挡、闪避、技能树、死亡重开、音效俱全 |
| **耗时** | TODO 3 写个大概，比如「3 周，每天 2~3 小时」 |

---

## 亮点

**① 手感优先**
四段连击带前冲、命中顿感、受击击退与 0.18 秒硬直、0.15 秒完美格挡窗口、冲刺全程无敌帧。这些不是配置出来的，是逐帧调参 + 让状态机接管控制权做出来的。

**② 逻辑自己写，不交给 Animator**
12 个角色状态全部手写有限状态机，Animator 只负责播片。动画播完了、按键按下了、能不能打断 —— 所有判断都在 C# 里，可读、可测、可改。

**③ 一条完整的独立链路**
不只是写代码：Git 版本管理（9 次按功能拆分的提交）、资源目录规划、ScriptableObject 数据驱动、音频系统、构建发布、设计文档（88 KB，写的是"为什么"）。

---

## 操作

| 按键 | 动作 |
|---|---|
| `A` `D` | 移动 |
| `Space` | 跳跃 |
| `鼠标左键` | 攻击（连点接四段） |
| `Left Shift` | 冲刺（无敌帧） |
| `Q` | 格挡 / 回血（取决于技能树解锁了哪个） |
| `E` | 领域展开 |
| `Tab` | 技能树 |
| `R` | 重新开始 |

---

## 下载试玩

到 [Releases](https://github.com/sodadreams/demo/releases) 下载 zip，解压后双击 exe（无需安装，无需 Unity）。

想在编辑器里跑：Unity **6000.0.61f1**，打开 `Assets/Scenes/SampleScene.unity` 直接 Play。

---

# 以下给技术面试官

## 架构

```
Assets/Script/
├── Entity/        Entity / EntityState / Entity_Stats / Entity_Health / Entity_Combat
│                  伤害公式、受击链路、状态机基类 —— 全项目只在这里
├── Player/        Player + 12 个状态（idle / move / jump / fall / dash / attack / hit / block / dead…）
├── Enemy/         Enemy + 近战 / 远程状态
├── SkillSystem/   技能基类、SO 数据、领域展开、技能总管
├── UI/            技能树、血条、死亡演出
├── AudioManager.cs        音频总管（运行时建 6 声部轮询池）
└── AudioDataBaseSO.cs     SO 音频数据库
```

## 三个设计决定

**1. 状态名 == Animator 参数名**
`EntityState.Enter()` 直接 `anim.SetBool(stateName, true)`。省掉一层映射表，代价是改名要同步改两处。对手写状态机来说，少一个"可能对不上"的中间层更值 —— 错了当场报 `Parameter does not exist`，而不是静默播错动画。

**2. 伤害公式只有一个出口**
所有伤害都从 `Entity_Stats` 出去，`AttackData` 只负责打包"谁打的、第几段、什么元素"。完美格挡、元素克制、暴击各自只改自己的入口，不用在十几个地方同步公式。

**3. 领域展开只换"打到谁"，不换"打多少"**
`Player_Combat.GetDetectedColliders()` 是虚函数：普通攻击返回 `OverlapBoxAll` 的方框，领域激活时返回 `OverlapCircleAll` 的圆。`PerformAttack()` 里构造 `AttackData` 那一行**一个字没改** —— 判定范围变了，数值体系没被污染。

## 自己定位的 3 个静默失败 bug

| 现象 | 根因 |
|---|---|
| 玩家被打不后退 | ① 场景里的序列化值把 `knockbackForce` 覆盖成 0 ② 即使有值，下一帧也被 `MoveState` 的 `SetVelocity` 覆写 |
| 狂点攻击时"后座消失" | 冲量只在 `Enter()` 里施加，但连段切换不重进状态，2~4 段从来没有冲量 |
| 新状态的硬直逻辑不生效 | 状态名与 Animator 参数不一致，`SetBool` 静默失败 |

## 已知限制

- 单一敌人、单一场景（demo 规模）
- 无存档，技能解锁只在本次运行内有效
- 无手柄绑定（输入系统已支持，只是没配 binding）
- 死亡重开走同步 `LoadScene`，会有一次卡顿（异步加载 + 淡入淡出是下一步）

---

<sub>骨架最初来自公开教程，之后重写了受击硬直与击退、死亡演出与重开、回血光环、领域展开、音频系统、连击冲量逻辑。设计取舍与踩坑记录见 `Assets/Script/ARCHITECTURE.md`。</sub>
