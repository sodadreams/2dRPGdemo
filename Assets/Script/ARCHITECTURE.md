# 项目架构笔记

> **用途**：给人和 AI 快速接上下文。新会话只读这一个文件就能知道全貌，不必把 `Assets/Script/` 下的脚本全读一遍；要改哪个文件时再单独读那个文件。
>
> **引擎**：Unity 6（`rb.linearVelocity`，不是已废弃的 `rb.velocity`）｜URP 2D｜新输入系统
>
> **最后更新**：玩家 / 敌人「死亡流程」落地之后（停输入、尸体落地、敌人回 idle），见第 17 节。连击、冲刺、壁滑、墙跳、跳劈、伤害链路、特效第一层、敌人实战（远程 / 近战 / 转阶段 / 死亡）均已跑通并实测。

---

## 1. 一句话概括

2D 平台跳跃 + 四段连击 + 冲刺 + 壁滑/墙跳 + 跳劈的角色控制器。**手写状态机当大脑，Animator 只负责播片**——不用 Animator 的 Exit Time / 过渡时间做任何游戏逻辑判断。

伤害链路已经打通：**动画事件 → `Entity_Combat.PerformAttack()` → `AttackData` → `IDamagable.TakeDamage()` → `Entity_Health` → `HealthBarUI`**，全链路已实测通过。敌人已经能实战（第 16 节），玩家和敌人都会死（第 17 节）。下一步：受击硬直、VFX 续做、演示包装。

---

## 2. 当前进度（新会话先看这个）

| 模块 | 状态 | 说明 |
|---|---|---|
| 四段连击 | ✅ | `Player_BasicAttackState` + basicAttack 子状态机 |
| 冲刺 dash | ✅ | start → loop → end 三段式 |
| 壁滑 / 墙跳 | ✅ | `Player_WallSlideState` / `Player_WallJumpState` |
| 跳劈 | ✅ | `Player_JumpAttackState` |
| 属性系统 | ✅ | `Stat` + `Stats_OffenseGroup` / `Stats_DefenseGroup`，数值都收口在 `Entity_Stats` |
| 生命值 / 伤害结算 | ✅ | `Entity_Health` + `Player_Health`（无敌帧 / 击退 / 闪白） |
| 血条 UI | ✅ | `HealthBarUI`，玩家和敌人共用；场景里已有 Player 的实例 |
| **攻击判定** | ✅ 代码通 | `Entity_Combat` / `Player_Combat` / `AttackData` / `StatMultiplierData`，**场景里尚未实测** |
| 元素伤害 | ⚠️ 半成 | 公式有了，但**不吃总伤 / 段倍率**；「最高伤害并列 → None」的判定还没写进文件 |
| 敌人 | ✅ 可实战 | 远程投掷（动画事件驱动）/ 近战 / 转阶段 / 死亡消失全部跑通，见第 16 节 |
| 玩家死亡 | ✅ | 停输入、尸体留在地上、敌人回 idle，见第 17 节；**死亡 CG / 重开场景还没接** |
| 受击硬直 | ⬜ 未做 | 只有闪白 + 击退，没有控制锁定 |
| VFX | ⚠️ 起步 | `Entity_VFX`（残影 + `SpawnVFX`）/ `Player_VFX`（dash 起步），见第 15 节 |
| 瓦片地图 | ⚠️ 半修 | PPU 已改对；**材质丢失（粉红大块）还没修**，见第 9 节 |
| **格挡 block** | ✅ | 四段动画（start/pose/blocking/end）+ 完美/普通双判定 + 冷却，见第 18 节 |
| **技能数据 / 冷却** | ✅ | `Skill_DataSO` 提供数值，`Player_SkillManager` 统一管"解锁 + 冷却"，见第 19 节 |
| **技能树 UI** | ✅ 基础跑通 | Tab 开关、解锁/前置/互斥、提示框、技能点显示，见第 19 节 |
| 中文字体 | ✅ | VonwaonBitmap-16px → TMP 点阵图集，参数见 19.7 |
| 完美格挡 VFX | ⚠️ 起步 | `Player_VFX.PlayPerfectBlock()`，位置用 `perfectBlockPoint` + `perfectBlockOffset`，见 18.8 |
| 音效 | ⬜ 未做 | 全项目没有任何 `AudioSource` |

---

## 3. 文件地图

### 3.1 核心 / 基类

| 文件 | 职责 |
|---|---|
| `Assets/Script/Entity/Entity.cs` | 基类：持有 `rb` / `anim` / `stats` / `health` / `stateMachine`；地面与墙壁检测；`SetVelocity()` / `HandleFlip()` / `Flip()`；**动画事件的转发入口** |
| `Assets/Script/Entity/EntityState.cs` | 状态基类：`stateName` 对应的 bool 自动开关、`stateTimer`、两个事件标记 `animStartOver` / `animEndOver`、`UpdateAnimationParameters()` |
| `Assets/Script/StateMachine.cs` | 只有 `Initialize` / `ChangeState` / `Update`，**没有同状态保护**（切到同一个状态会真的 Exit+Enter） |
| `Assets/Script/AnimationEventReceiver.cs` | 挂在 `Player/Animator` 子物体上，把动画事件转发给 `Entity` 和 `Entity_Combat` |
| `Assets/Script/Entity/Entity_Stats.cs` | 属性表 + **所有伤害公式的唯一出口** |
| `Assets/Script/Entity/Entity_Health.cs` | 生命值基类：`IDamagable` 实现、伤害结算、三个事件、`Heal` |
| `Assets/Script/Player/Player_Health.cs` | 玩家血量子类：无敌帧、击退、受击闪白 |
| `Assets/Script/HealthBarUI.cs` | 通用血条，Player / Enemy 共用 |
| `Assets/Interface/IDamagable.cs` | `bool TakeDamage(float damage, float elementalDamage, ElementType elementType, Transform damageDealer)` |
| `Assets/Enum/ElementType.cs` | `None / Fire / Ice / Lightning` |

### 3.2 玩家

| 文件 | 职责 |
|---|---|
| `Assets/Script/Player/Player.cs` | 持有全部状态实例、`PlayerInputSet`、各项手感数值；**死亡统一入口在 `Update()` 里**（见 17.2） |
| `Assets/Script/Player/PlayerStates/PlayerState.cs` | Player 状态基类：缓存 `rb` / `anim` / `input`；每帧喂 `yVelocity`；**dash 的触发也在这里**（含冷却判断） |
| `Assets/Script/Player/PlayerStates/Player_GroundState.cs` | 地面公共输入：跳 / 攻击 / 掉出地面（**文件名是 GroundState，类名是 `Player_GroundedState`**） |
| `Assets/Script/Player/PlayerStates/Player_IdleState.cs` | 站立，有横向输入 → move |
| `Assets/Script/Player/PlayerStates/Player_MoveState.cs` | 移动，无横向输入 → idle |
| `Assets/Script/Player/PlayerStates/Player_AiredState.cs` | 空中公共：空中横向控制、落地回 idle |
| `Assets/Script/Player/PlayerStates/Player_JumpState.cs` | 上升段 → `y<0` 切 fall；碰墙切 wallSlide；按攻击切 jumpAttack |
| `Assets/Script/Player/PlayerStates/Player_FallState.cs` | 下落段，落地 → idle；碰墙且有输入 → wallSlide。**注意它有 `if (stateMachine.currentState != this) return;` 守卫**，是防"切完状态后子类代码继续改状态"的样本 |
| `Assets/Script/Player/PlayerStates/Player_BasicAttackState.cs` | 四段连击 + 收招（核心难点，见 6.2 / 6.3） |
| `Assets/Script/Player/PlayerStates/Player_DashState.cs` | 冲刺 start/loop/end 三段式（见第 10 节） |
| `Assets/Script/Player/PlayerStates/Player_WallSlideState.cs` | 壁滑：贴墙缓降；贴图本身画在左侧，进状态时 `flipX` + 左移 0.13 修正 |
| `Assets/Script/Player/PlayerStates/Player_WallJumpState.cs` | 墙跳：向反方向弹出 |
| `Assets/Script/Player/PlayerStates/Player_JumpAttackState.cs` | 跳劈：进入时给一个抛物线速度，落地播完才回 idle |
| `Assets/Script/Player/PlayerStates/Player_Combat.cs` | `Entity_Combat` 的子类：**只回答「现在打第几段」**，其余全在基类 |
| `Assets/Script/Player/PlayerStates/Player_DeadState.cs` | 死亡：停输入、清水平速度、留在地上；`Update()` 故意为空（见 17.2） |
| `Assets/Script/Player/Player_VFX.cs` | `Entity_VFX` 子类：把通用原语组装成游戏事件（`PlayDashStart` / `PlayDashEnd`），见第 15 节 |

### 3.3 战斗与数值（伤害链路的核心，本次新增）

| 文件 | 职责 |
|---|---|
| `Assets/Script/Stats/Stat.cs` | 只有一个 `baseValue` 的包装类 + `GetValue()`。以后加装备/buff 修饰只改这里 |
| `Assets/Script/Stats/Stats_OffenseGroup.cs` | 进攻组：`physicalDamage` / `fireDamage` / `iceDamage` / `lightningDamage` / `armorReductionPercent`（**0~1**） |
| `Assets/Script/Stats/Stats_DefenseGroup.cs` | 防御组：`armor` / `maxHp` / `fireRes` / `iceRes` / `lightningRes`（**0~100**） |
| `Assets/Script/StatMultiplierData.cs` | `[Serializable]` 倍率配置：四段攻击倍率（.7/.9/1.1/1.3）+ 总伤 `phyiscal` / `elemental` |
| `Assets/Script/AttackData.cs` | 一次攻击的伤害结果。**构造时就把物理和元素伤害都算完**，外部只读字段 |
| `Assets/Script/Entity/Entity_Combat.cs` | 攻击执行：检测框 `OverlapBoxAll` → 遍历命中 → `TakeDamage`；附带 Gizmos 可视化 |
| `Assets/Script/Entity/Entity_VFX.cs` | 通用特效工具箱：残影 `StartGhosts` / `StopGhosts` / `SpawnGhost`，一次性特效 `SpawnVFX`，见第 15 节 |

### 3.4 资源

| 文件 | 说明 |
|---|---|
| `Assets/Animation/AnimationController/Player.controller` | 唯一的 Animator Controller（Base Layer + basicAttack / playerDash 等子状态机） |
| `Assets/InputSystem/PlayerInputSet.inputactions` | 输入配置（Move / Jump / Attack / Dash） |
| `Assets/Graphics/background/CastleTiles.png` | 城堡 tileset（32×32 切片，**PPU 已改为 32**） |
| `Assets/Tiles/CastleTiles_0..50.asset` | 51 个 Tile 资源，都还在 |

### 3.5 敌人（浮空远程 + 近战 + 转阶段，框架已搭，见第 16 节）

| 文件 | 职责 |
|---|---|
| `Assets/Script/Enemy/Enemy.cs` | 敌人根组件：感知距离 / 攻击节奏 / 悬停 / 转阶段阈值 + 全部状态实例 + 给状态用的小工具（`DirToTarget` / `FaceDirection` / `HoverVelocity` / `CanAttack`） |
| `Assets/Script/Enemy/EnemyStates/EnemyState.cs` | 敌人状态基类。**三个统一决策都在这里**：自己死亡 → `die`；玩家死亡 → 回 `idle`；`phaseTwoPending` → PhaseTwo。所以每个状态都不用自己写 |
| `Assets/Script/Enemy/EnemyStates/Enemy_IdleState.cs` | 待机悬停，进视野 → Move |
| `Assets/Script/Enemy/EnemyStates/Enemy_MoveState.cs` | 敌人的"大脑"：维持对峙距离 + 决定近战还是投掷 |
| `Assets/Script/Enemy/EnemyStates/Enemy_MeleeState.cs` | 近战：原地转身 → 播动画（伤害靠动画事件 `AttackTrigger`） |
| `Assets/Script/Enemy/EnemyStates/Enemy_ThrowState.cs` | 远程：播动画，**动画事件 `ThrowTrigger` 到的那一帧才出手**（`Enemy.ThrowProjectile()` → `OnThrowEvent()`），不是计时器 |
| `Assets/Script/Enemy/EnemyStates/Enemy_PhaseTwoState.cs` | 转阶段演出：定住 + 无敌 + 播变身动画，`Exit()` 时才真正改数值 |
| `Assets/Script/Enemy/EnemyStates/Enemy_DeathState.cs` | 死亡：停住、保留重力让它落到地上、`rb.excludeLayers` 排除 `Player`/`Enemy`（**不关 Collider**，关了会穿过地板掉出去）、播死亡动画、10 秒后销毁 |
| `Assets/Script/Enemy/Enemy_Health.cs` | `Entity_Health` 子类：只加 `invulnerable` 开关 + 受击闪白 |
| `Assets/Script/Enemy/Enemy_Launcher.cs` | 投掷出口：算好 `AttackData` 塞给飞行物，偏移随朝向镜像 |
| `Assets/Script/Enemy/Enemy_Projectile.cs` | 投掷物本体：直线/抛物线飞行、超时自毁、命中 `IDamagable` 后消失 |

---

## 4. 状态机的运转机制（理解这个，其余都好懂）

1. `Entity.Awake()` 里 `stateMachine = new StateMachine()`，**全项目只有这一个实例**；同一个 Awake 里还抓 `stats = GetComponent<Entity_Stats>()`、`health = GetComponent<Entity_Health>()`。
   - `Player.Awake()` 里**绝对不能再 new 一个 StateMachine**。否则 `Entity` 的动画事件方法读到的是另一个空实例，`currentState` 为 null → NullReferenceException。（这个坑踩过）
2. `Player.Awake()` 里 `new` 出各个状态实例，构造时传 `(this, stateMachine, stateName)`。
3. `Player.Start()` 里 `stateMachine.Initialize(idleState)`。
4. `Player.Update()`：先 `base.Update()`（`Entity` 里做地面/墙壁检测），**再** `stateMachine.Update()`。顺序不能反，否则状态机读到的是上一帧的检测结果。
5. `EntityState.Enter()`：`anim.SetBool(stateName, true)` + 把 `animStartOver` / `animEndOver` 两个标记清掉。
6. `EntityState.Exit()`：`anim.SetBool(stateName, false)`。

**关键约定：`stateName` 就是这个状态对应的动画器 Bool 参数名。**

- `idle` / `move` / `attacking` / `dash` / `wallSlide` / `jumpAttack`
- `Player_JumpState`、`Player_FallState`、`Player_WallJumpState` 三者的 stateName 都是 `"jumpFall"`（共用一个 jump/Fall 混合树）

7. 子类 `Update()` 里，**凡是 `base.Update()` 之后还想继续用自己状态的，必须先 `if (stateMachine.currentState != this) return;`**
   原因：C# 的 `base.Update()` 是普通方法调用，父类里 `ChangeState` 之后不会自动跳出子类——调用栈会一层层返回，子类后半段照样执行。
   （例外：`Player_BasicAttackState` 靠 `leaving` 标志防重复退出，`Player_DashState` 靠 `stateMachine.currentState == this` 判断。）

---

## 5. 状态类继承树

```
EntityState                      ← stateName / stateTimer / animStartOver / animEndOver
└─ PlayerState                   ← 缓存 player / rb / anim / input（+ dash 触发）
   ├─ Player_GroundedState       ← 跳 / 攻击 / 掉出地面（地面公共输入）
   │  ├─ Player_IdleState
   │  └─ Player_MoveState
   ├─ Player_AiredState          ← 空中横向控制 / 落地
   │  ├─ Player_JumpState
   │  └─ Player_FallState
   ├─ Player_BasicAttackState    ← 直接继承 PlayerState，绕开 Grounded 的自动切换
   ├─ Player_DashState           ← 直接继承 PlayerState，同上（冲刺不能被跳/移动打断）
   ├─ Player_WallSlideState      ← 直接继承 PlayerState
   ├─ Player_WallJumpState       ← 直接继承 PlayerState
   ├─ Player_JumpAttackState     ← 直接继承 PlayerState
   └─ Player_DeadState           ← 直接继承 PlayerState（停输入 / 尸体留在地上，见第 17 节）

EnemyState                       ← 同上，另外在 Update() 里统一做三个决策
├─ Enemy_IdleState               ← 悬停；玩家死了就老实待着
├─ Enemy_MoveState               ← 敌人的"大脑"：走位 + 决定近战还是投掷
├─ Enemy_MeleeState
├─ Enemy_ThrowState
├─ Enemy_PhaseTwoState           ← 转阶段演出（无敌 + 定身）
└─ Enemy_DeathState              ← 死亡：落地 + 延迟销毁
```

`BasicAttack` / `Dash` / `WallSlide` / `WallJump` / `JumpAttack` / `Dead` 都**刻意绕开** `Player_GroundedState`：这些期间必须屏蔽跳 / 移动 / 掉落的自动切换。

**dash 的触发写在 `PlayerState.Update()`（所有 Player 状态的公共父类）里**，带 `stateMachine.currentState != player.dashState` 保护，防止冲刺中再按 Shift 重开导致 `dashPhase` 倒退卡死；解锁与冷却判断统一问 `Player_SkillManager.CanUseDash`（见第 17 节）。

**敌人的三个统一决策写在 `EnemyState.Update()`**：自己死亡 → `die`；**玩家死亡 → 回 `idle`**；`phaseTwoPending` → `phaseChange`。

### 5.1 玩家手感数值（`Player` 上的公开字段，Inspector 可调）

| 字段 | 当前值 | 说明 |
|---|---|---|
| `moveSpeed` | 5 | 地面移速 |
| `inAirMoveMultiplier` | 0.7 | 空中移速倍率 |
| `jumpForce` | 5 | 起跳初速 |
| `wallJumpForceX` / `wallJumpForceY` | 5 / 5 | 墙跳 |
| `wallSlideSlowMultiplier` | 0.5 | 壁滑时下落速度倍率 |
| `comboResetTime` | 1 | 连击窗口（秒），超出则从第 1 段重打 |
| `dashSpeed` / `dashDuration` | 10 / 0.2 | 冲刺速度与总时长（含 start 段） |
| `dashCoolDown` / `nextDashTime` | ~~0.1 / 运行时~~ | **已移出 Player**：冷却秒数和解锁状态统一由 `Player_SkillManager` 提供 —— `Player_SkillManager.CanUseDash`（= 解锁 + 不在冷却）、`StartDashCooldown()` / `ResetDashCooldown()`，秒数读 `dashData.cooldown`（dash 的 `Skill_DataSO`）。起算点仍是 `Player_DashState.Exit()`（不是 `Enter()` —— 冲刺本身就有 0.2 秒，从进入算的 0.1 秒会被整段盖住）。格挡同理：`CanUseBlock` / `StartBlockCooldown` / `ResetBlockCooldown` / `blockData.cooldown` |
| `jumpAttackVelocity` | Vector2 | 跳劈进入时施加的速度 |

### 5.2 地面/墙壁检测（`Entity`）

- `groundCheck` 向下打 `.5` 的射线 → `groundDetected`
- `wallCheck_1` / `wallCheck_2` 沿 `facingDir` 各打一条 `.5` 的射线 → **两条都命中才算 `wallDetected`**
- `whatIsGround` 为 0 时，`Awake` 自动补成 Ground 层（防止忘了勾 LayerMask）
- `OnDrawGizmos()` 画出这几条射线

---

## 6. 动画事件（当前模型）

### 6.1 为什么要中转

Animator 挂在子物体 `Player/Animator` 上，而 **Unity 的动画事件只会发给和 Animator 同一个 GameObject 上的脚本**。所以子物体上挂 `AnimationEventReceiver`，往上 `GetComponentInParent<Entity>()` 转发。

### 6.2 四个事件函数（旧的多事件方案已废弃）

| AnimationEvent Function | 中转方法 | 语义 | 用在谁身上 |
|---|---|---|---|
| `Anim_StartOver` | `Entity.AnimationStartOver()` → 当前状态 `AnimStartOver()` | **这一段**播完了（推进 / 换阶段） | 玩家：BasicAttack / Dash / WallSlide / JumpAttack |
| `Anim_EndOver` | `Entity.AnimationEndOver()` → 当前状态 `AnimEndOver()` | **整个流程**播完了（真正离开状态） | 玩家同上；敌人 attack / throw / die / phaseChange |
| `AttackTrigger` | `AnimationEventReceiver.AttackTrigger()` → `Entity_Combat.PerformAttack()` | **这一帧造成伤害** | 玩家 + 敌人近战 |
| `ThrowTrigger` | `AnimationEventReceiver.ThrowTrigger()` → `Enemy.ThrowProjectile()` → `Enemy_ThrowState.OnThrowEvent()` | **这一帧松手**，扔出投掷物 | 只有敌人远程 |

前两个走的是"置标记"：

```
动画事件 Function = "Anim_StartOver" / "Anim_EndOver"
   ↓（Animator 子物体上的 AnimationEventReceiver）
Entity.AnimationStartOver() / AnimationEndOver()
   ↓
stateMachine.currentState.AnimStartOver() / AnimEndOver()   ← 只把标记置 true
   ↓
对应状态的 Update() 看到标记 → 消费掉，再做决策
```

后两个是**直接调用**，不置标记：

- `AttackTrigger` 本来就这样（伤害判定必须精确到帧，等 Update 会晚一帧）。
- `ThrowTrigger` 同理：投掷物生成是一次性的，不需要在 Update 里再决策一次。`Enemy.ThrowProjectile()` 用 `stateMachine.currentState != throwState` 兜住"动画和状态脱节"的情况（打 warning 后忽略）。

新加动画段落时，**优先复用这四个**，不要为每段动画新增一个事件函数——事件链越长越容易静默失败。

### 6.3 铁律

- **动画事件回调里绝不 `ChangeState`**，只置标记，决策统一在 `Update`。
- **方法名 = 动画事件 Function 字符串，必须一字不差**。改名后 clip 里的字符串也要同步，否则**静默失败**（Console 不报错，人物永远停在一帧）。
- 标记要在 `Enter()` 里清，`Update()` 里**消费后立刻置 false**，否则同一帧或下一帧会重复决策。
- **标记只在「当前那个状态」的 Update 里被消费**。状态一旦退出，它就不再执行，此时置标记等于扔进黑洞。
- clip 的 **Loop Time**：一次性动作关，需要循环的（`Dash_Loop`）才开。

---

## 7. 动画器现状（Player.controller）

### 7.1 代码里引用到的参数

| 参数 | 类型 | 谁在用 |
|---|---|---|
| `idle` / `move` / `jumpFall` / `attacking` / `dash` / `wallSlide` / `jumpAttack` | Bool | 各自状态的 stateName，**自动开关** |
| `yVelocity` | Float | `PlayerState.UpdateAnimationParameters()` 喂给 jump/Fall 混合树 |
| `comboStep` | Int | 第几段（1~4） |
| `isRecover` | Bool | 这段播完是收招还是接下一段 |
| `stepEnd` | Trigger | 通知「这一段结束了」，驱动 `AttackN → empty` |
| `dashStartOver` | Bool | start 播完 → 放行 Dash_Loop |
| `dashEnding` | Bool | 该播收尾 → 放行 Dash_End |
| `wallSlideContactOver` | Bool | 壁滑贴墙段播完 |
| `jumpAttackStartOver` | Bool | 跳劈下落段播完 |
| `jumpAttackPerformed` | Trigger | 跳劈落地 |

> `dashStartOver` / `dashEnding` / `wallSlideContactOver` / `jumpAttackStartOver` 都是**单向放行的闸门**：状态里置 true、`Exit()` 里清 false。它们不是「当前状态」信号。

### 7.2 Base Layer 规则

- 每个状态有一条「自己的 bool == false → Exit」的线。
- **Entry 的线有优先级（列表顺序）**，写新状态时要把它排到前面，否则会被 `move` / `jumpFall` 抢先。
- 默认状态：`playerIdle`。

### 7.3 basicAttack 子状态机（四段连击）

```
Entry(attacking==true) ─▶ basicAttack 子状态机 ─▶ empty（岔路口）
                                                  ├─ comboStep==1 && !isRecover ─▶ Attack1
                                                  ├─ comboStep==2 && !isRecover ─▶ Attack2
                                                  ├─ comboStep==3 && !isRecover ─▶ Attack3
                                                  ├─ comboStep==4 && !isRecover ─▶ Attack4
                                                  ├─ comboStep==N && isRecover  ─▶ AttackN_Recover
AttackN ──[stepEnd trigger]──▶ empty ──[isRecover==false]──▶ AttackN+1
AttackN_Recover ──[attacking==false + Exit Time]──▶ Exit
```

> ⚠️ `AttackN_Recover → Exit` 这 4 条线是**用户自己调通的**（勾了 Exit Time）。**不要删、不要改**——上次建议删掉直接把人物卡死在动画里了。

### 7.4 动画器的真实运行模型（别再误解成流水线）

Animator **不是流水线，没有「轮到谁」**。每一帧它只做一件事：

> 看**当前状态**伸出去的所有过渡线，按 Inspector 里的**从上到下**顺序逐条判断条件，**第一条满足的立刻走**。

由此推出三个结论：

1. **提前退出是可能的**。只要当前状态上有一条直通 `Exit` 的线且条件成立，人当场就走。
2. **图上看起来一节一节往下，是条件造成的，不是拓扑强制的**。
3. **唯一会让它「等」的东西**：过渡勾了 **Exit Time**，以及 **Transition Duration**。

---

## 8. 生命 / 伤害 / 血条系统

### 8.1 分层

```
IDamagable（接口）        ← 谁能被打
   └─ Entity_Health       ← 血量 + 伤害结算 + 三个事件
        └─ Player_Health  ← 无敌帧 / 击退 / 闪白

Entity_Stats（独立组件）  ← 属性表 + 所有伤害公式的唯一出口（两个 Group 里放 `Stat`）
                            同一个物体上，Entity.Awake 会顺手抓一份

Entity_Combat（组件）      ← 谁被打到（OverlapBoxAll + Gizmos）
   └─ Player_Combat        ← 只回答「现在打第几段」

HealthBarUI（组件）        ← 表现层，订阅 OnHealthChanged / OnDeath
```

> **分层铁律**：`Entity_Stats` 只懂公式、不知道「第几段」；`Entity_Combat` 只懂几何和打谁；**只有 `StatMultiplierData` 知道有四段**。

### 8.2 属性数据（`Stat` / 两个 Group / `StatMultiplierData`）

**为什么多包一层 `Stat`**：以后要给属性加修饰（装备加成、buff 层数、等级成长），只需要改 `Stat` 一个类，所有公式都不用动。

```csharp
[Serializable] public class Stat
{
    [SerializeField] private float baseValue;
    public float GetValue() => baseValue;
}
```

| 组 | 字段 | 单位 / 范围 |
|---|---|---|
| `Stats_OffenseGroup` | `physicalDamage` / `fireDamage` / `iceDamage` / `lightningDamage` | 数值随意 |
| | `armorReductionPercent` | **0 ~ 1**（护甲穿透） |
| `Stats_DefenseGroup` | `armor` | 与公式里的 K = 100 比较 |
| | `maxHp` | 数值随意，**`Entity_Health.maxHealth` 就是读它** |
| | `fireRes` / `iceRes` / `lightningRes` | **0 ~ 100**（内部 `/100` 转百分比） |

`StatMultiplierData`（`[Serializable]`，可以给不同武器/敌人各配一份）：

| 字段 | 默认 | 说明 |
|---|---|---|
| `basicAttackStep_1..4` | .7 / .9 / 1.1 / 1.3 | 四段基础攻击的倍率 |
| `phyiscal` | 1 | 总伤倍率（物理） |
| `elemental` | 1 | 总伤倍率（元素） |

```csharp
GetBasicAttackMultiplier(int step)   // switch 1~4；default → 1f（敌人/未知段数不打折）
```

### 8.3 `Entity_Stats` 的公式（唯一出口，状态类里不许另算）

| 方法 | 公式 | 备注 |
|---|---|---|
| `GetArmorReduction()` | `clamp(armorReductionPercent, 0, 1)` | 攻击方的穿透，不是减伤 |
| `GetArmorMitigation(穿透)` | `a = armor × (1 − 穿透)`；返回 `clamp(a / (a + 100), 0, 0.75)` | 递减收益，永远做不到 100% 免伤 |
| `GetElementalResistance(elem)` | `res / 100` 再 `clamp(0, 0.75)`；`None` → 0 | **抗性填 0~100，不是 0~1** |
| `GetMaxHp()` | `defense.maxHp.GetValue()` | `Entity_Health.maxHealth` 的来源 |
| `GetPhysicalDamage(total, step)` | `physicalDamage × total × step` | |
| `GetElementalDamage(out elem, total)` | 取火/冰/雷最大者为主元素，其余各按 **50%** 加算 | ⚠️ `total` 参数**目前没被使用**，见第 13 节 |

### 8.4 `Entity_Health`（伤害结算）

```csharp
public virtual bool TakeDamage(float damage, float elementalDamage, ElementType element, Transform damageDealer)
```

流程：

1. `isDead` → 返回 `false`
2. `AttackEvaded()`（子类重写，无敌帧/闪避）→ 返回 `false`
3. 从 `damageDealer.GetComponentInParent<Entity_Stats>()` 拿攻击方属性（**可能为 null**）
4. `mitigation` = 自己的护甲减伤；`resistance` = 自己的元素抗性
5. `physicalTaken = damage × (1 - mitigation)`，`elementalTaken = elementalDamage × (1 - resistance)`
6. `DamageEffect(damageDealer, physicalTaken)` ← **子类的受击表现钩子，注意传进去的是物理伤害**
7. `ReduceHealth(physicalTaken + elementalTaken)` → clamp 到 0、记 `lastDamageTime`、发 `OnHealthChanged`、≤0 时 `Die()`
8. 发 `OnDamaged(damageDealer)`，返回 `true`

**返回值语义**：`true` = 这一下打实了。用来做打击反馈、穿透、弹反、命中音效。

**`maxHealth` 是只读属性，不是字段**：`public float maxHealth => entityStats.GetMaxHp();`

血量上限直接来自 `Entity_Stats`，所以 **`Entity_Health` 必须和 `Entity_Stats` 挂在同一个物体上**——否则 `Awake()` 里第一句 `currentHealth = maxHealth` 就空引用了。

三个事件（表现层全订阅这里）：

| 事件 | 参数 | 订阅者 |
|---|---|---|
| `OnDamaged` | 攻击者 `Transform` | 暂无 |
| `OnHealthChanged` | 当前血量, 最大血量 | `HealthBarUI` |
| `OnDeath` | 无 | `HealthBarUI`（隐藏血条） |

`Heal(float)` 也会发 `OnHealthChanged`。

### 8.5 `Player_Health`（子类重写）

| 重写 | 行为 |
|---|---|
| `Awake()` | `base.Awake()` + 记住精灵原色 |
| `AttackEvaded()` | `Time.time < invincibleUntil`（无敌帧内这一刀无效） |
| `DamageEffect()` | 开无敌；`Mathf.Sign(自己 - 攻击者)` 决定方向，`rb.linearVelocity = (dir × knockbackForceX, knockbackForceY)`；启动闪白协程 |

默认值：`invincibleDuration = 1`，`knockbackForceX = 5`，`knockbackForceY = 8`，`flashDuration = 0.12`。

### 8.6 `HealthBarUI`（通用血条）

**同一个脚本给 Player 和 Enemy 用**，靠 `Start()` 自动判断模式：

```
target 为空 → GetComponentInParent<Entity_Health>()   （敌人血条挂在敌人下面时自动绑）
           → 兜底 FindFirstObjectByType<Player_Health>()
```

| 模式 | 判定 | 位置怎么算 |
|---|---|---|
| **挂载** | 血条是目标的子物体，且不在 Screen Space - Overlay 的 Canvas 上 | `Start` 时记住「你摆的世界偏移 + 世界朝向」，之后 `LateUpdate` 每帧写回**世界坐标** |
| **跟随** | 血条在 Canvas 上 | 世界坐标 → 屏幕坐标，位置 = 目标 + `worldOffset` |

**挂载模式为什么不会再被翻转**：`Entity.Flip()` 用的是 `transform.Rotate(0,180,0)`，父级翻转只影响 local；而血条每帧重新写 `transform.position` / `transform.rotation`（世界属性，赋值时自己反算 local），等于脱离父级变换。（之前用 `localScale.x = -2` 翻转，才会把血条镜像过去。）

- 填充支持两种：uGUI `Slider`（优先，`GetComponent<Slider>()`）或裸 `Image`（`Type = Filled`，写 `fillAmount`）
- `targetFill` 由 `OnHealthChanged` 更新，`Update` 里用 `lerpSpeed` 平滑逼近，`ApplyFill` 落地
- 位置更新放 `LateUpdate`（等 Cinemachine 算完），否则会抖
- `OnDestroy` 里必须退订事件
- `hideOnDeath = true` 时，`OnDeath` → 隐藏血条

### 8.7 攻击判定（`Entity_Combat` / `Player_Combat` / `AttackData`）

**这一环已经接上了**，完整链路：

```
攻击动画的判定帧
  └─ 动画事件 AttackTrigger()          ← 打在 clip 上，不是每帧
       └─ AnimationEventReceiver.AttackTrigger()
            └─ Entity_Combat.PerformAttack()
                 ├─ GetCurrentAttackStep()              → 玩家返回 CurrentComboStep(1~4)，敌人返回 0
                 ├─ checkIndex = Max(0, step - 1)       → 段号 1~4 ↔ 数组 0~3
                 ├─ new AttackData(stats, statMultiplier, step)   → 伤害在这里一次算完
                 └─ foreach 命中体 → GetComponentInParent<IDamagable>() → TakeDamage(...)
```

`AnimationEventReceiver` 的两个字段都在 `Awake()` 里用 **`GetComponentInParent`** 抓——这个脚本挂在 Animator 子物体上，`GetComponent` 是抓不到的：

```csharp
entity = GetComponentInParent<Entity>();
entityCombat = GetComponentInParent<Entity_Combat>();
```

`AttackTrigger()` **无参**（早期为了传段号加过 `int comboStep`，后来段号改由组件自己「拉」，签名就退回无参了）。

#### 段号为什么是「拉」而不是「推」

`PerformAttack()` 不接收段号，而是问自己这一份 `GetCurrentAttackStep()`：

```csharp
protected virtual int GetCurrentAttackStep() => 0;                    // Entity_Combat：敌人默认第 0 段
protected override int GetCurrentAttackStep() => player.basicAttackState.CurrentComboStep;   // Player_Combat
```

- 好处：动画事件不用关心段号，敌人/玩家共用同一套判定逻辑。
- ⚠️ **基类必须返回 `0` 而不是 `1`**：倍率表 `basicAttackStep_1 = .7f`，若敌人默认返回 1，它所有攻击都会被永久打成 70%。
- ⚠️ `Player_Combat.Awake()` 里**必须先 `base.Awake()`**，否则基类的 `stats` 是 null，`PerformAttack()` 直接 `LogError` 返回。

#### `PerformAttack()` 的结构

```csharp
if (stats == null)                { Debug.LogError(...); return; }
if (statMultiplier == null)       { Debug.LogError(...); return; }
int currentStep  = GetCurrentAttackStep();
int checkIndex   = Mathf.Max(0, currentStep - 1);
AttackData data  = new AttackData(stats, statMultiplier, currentStep);   // 一刀只算一份
foreach (var target in GetDetectedColliders(checkIndex))
{
    IDamagable d = target.GetComponentInParent<IDamagable>();
    if (d == null) continue;                       // 检测框打到地形/装饰时直接跳过
    d.TakeDamage(data.physicalDamage, data.elementalDamage, data.elementType, transform);
}
```

**`damageDealer` 传 `transform`（攻击者自己）**，不是命中物——`TakeDamage` 会拿它去 `GetComponentInParent<Entity_Stats>()` 读护甲穿透。

#### 检测框（`targetCheck` / `targetCheckSize` / `whatIsTarget`）

| 字段 | 说明 |
|---|---|
| `targetCheck` | `Transform[]`，每段一个空子物体，**必须是 Player 的子物体**，这样 `Entity.Flip()` 的 `transform.Rotate(0,180,0)` 会自动带着它翻 |
| `targetCheckSize` | `Vector2[]`，**全宽全高**（不是半径）；`OnValidate()` 自动同步长度，新元素默认 `(1.5, 1)` |
| `whatIsTarget` | `LayerMask`，**为 0 时 `OverlapBoxAll` 永远返回空数组，静默打不到人** |

两种检测方式：`OverlapBoxAll(center, size, angle, mask)`（当前用的矩形）与 `OverlapCircleAll`（早期圆形，已弃用）。

**取角度的坑（不报错，只表现为「朝右打得准，一转身就歪」）**：

```csharp
Vector2 axis = targetCheck[i].right;
return Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg;
```

不能用 `eulerAngles.z`。角色翻转是绕 Y 轴 180°（`Ry(180)·Rz(θ)`），`eulerAngles` 是 `(0,180,θ)`，`.z` 给出 θ，而实际需要的镜像角是 **180 − θ**。`transform.right` 是世界空间向量，天然带上了这个镜像。

#### 可视化

`OnDrawGizmos` 每段画一个方框（4 段 4 色 + 段号 `Handles.Label`，包在 `#if UNITY_EDITOR` 里）：

```csharp
Gizmos.matrix = Matrix4x4.TRS(center, Quaternion.Euler(0, 0, angle), Vector3.one);
Gizmos.DrawCube(Vector3.zero, size);        // 实心，alpha 0.12
Gizmos.DrawWireCube(Vector3.zero, size);    // 线框
Gizmos.matrix = oldMatrix;                  // 必须还原，否则污染其它脚本的 gizmo
```

因为 `DrawWireCube` 没有旋转参数，所以用 `Gizmos.matrix` 把整个坐标系转过去，再在原点画。

#### 接线注意（踩过的坑）

1. `GetComponentInParent<IDamagable>()`，不要 `GetComponent<IDamagable>()`——碰撞体常常在子物体上。
2. 同一个物体上**不要同时挂 `Entity_Health` 和 `Player_Health`**，会重复结算。
3. 同一敌人身上有多个 Collider 时会被 `OverlapBoxAll` 命中多次 → **目前同一个目标会被结算 N 次**，是已知未修问题（见第 13 节）。
4. `Entity_Health.Awake()` 里不要读其它组件的运行时值（组件 Awake 顺序不确定），它现在只做 `currentHealth = maxHealth`。
5. 举盾/无敌等「这一刀不生效」统一走 `Entity_Health.AttackEvaded()`，不要在调用方判。

### 8.8 调试血量的小技巧

`currentHealth` 是**自动属性**，不参与序列化，所以 **Inspector 里看不见、也改不了**（这是刻意的，见第 11 节第 5 条）。

- 不要试图用 `[SerializeField]` 让它显示——**`[SerializeField]` 贴在属性上是无效的**（能编译，但 Unity 直接忽略）。
- 想看值：在要查的地方临时 `Debug.Log(currentHealth);`，或者给 `TakeDamage` 打断点。
- 想手动扣血测试血条：临时写一行 `TakeDamage(20f, 0f, ElementType.None, transform);` 触发即可。

---

## 9. 瓦片地图现状

**问题一：瓦片没铺满格子 → 已修**

`CastleTiles.png.meta` 的 `spritePixelsToUnits` 从 128 改成了 **32**。

原因：精灵是 32×32 切片，Grid 的 Cell Size 是 1 单位。PPU=128 时一个 32px 精灵只有 **0.25 个世界单位**，所以每块瓦片只占格子的 1/4。PPU 必须等于**切片的像素宽高**（32）才对。

> 以后换任何 tileset 都先确认：切片尺寸 = PPU = Grid Cell Size（默认 1 单位）。

**问题二：粉红/红色大块 → 未修（材质丢失）**

- 现象：Tilemap 和几个 SpriteRenderer 渲染成整片洋红/粉色。
- 根因：场景里 5 个渲染器的 `m_Materials` 指向 material guid `a97c105638bdf8b4a8650670310a4cd3`，而 **这个 .mat 文件在 `Assets` 下已经不存在了**（整个项目没有任何 `.mat`）。
- 修法（二选一）：
  1. 选中那个 SpriteRenderer / TilemapRenderer → Material 栏重新指定 **`Sprite-Lit-Default`**（URP 默认精灵材质）。
  2. 新建一个材质（URP 2D → Sprite Lit），再拖给用它的渲染器。
- 注意：**粉红不代表瓦片数据丢了**，Tilemap 上的 tile 还在，材质修好就会立刻显示出来。
- 另外 `Assets/Graphics/background/New Tile Palette.prefab`（Tile Palette 的调色板预制体）**已被删除**，需要时用 Tile Palette 窗口的 Create New Palette 重建，再把 `Assets/Tiles` 下的 tile 拖进去——只影响调色板操作，不影响场景。

**问题三：Tilemap 上的瓦片本身是好的**

`Assets/Tiles/CastleTiles_0..50.asset` 51 个都在，没有被删。

---

## 10. dash 的最终实现（定稿）

### 10.1 三段时间源，各管一段

| 段 | 播多久 | 谁决定 |
|---|---|---|
| `Dash_Start` | clip 自己的长度 | 动画事件 `animStartOver` |
| `Dash_Loop` | `Player.dashDuration` | 脚本 `stateTimer` |
| `Dash_End` | clip 自己的长度 | 动画事件 `animEndOver` |

> ⚠️ `stateTimer` 在 `Enter()` 里就赋值成 `dashDuration`，**包含 start 段**。所以真正留给 loop 的时间 = `dashDuration` − start 段长度（当前 0.2s，够用）。

### 10.2 脚本结构

状态字段：`dashDir`（进状态锁死）、`dashPhase`（0 start / 1 loop / 2 end）、`jumpBuffered`、`originalGravityScale`。

```
Enter() 锁方向 → phase=Start → stateTimer=dashDuration → 重力=0 → jumpBuffered=false
Update() 推速度（End 段推 0） → 跳只记账
         → animStartOver ⇒ phase=Loop + SetBool(dashStartOver, true)
         → animEndOver   ⇒ LeaveDashState()
         → [currentState==this && phase==Loop && stateTimer<0] ⇒ StartDashEndOrNot()
StartDashEndOrNot()  hasInput = moveInput.x!=0 || jumpBuffered || !groundDetected
                       ├ true  → LeaveDashState()        ← 一帧 dash_end 都不播
                       └ false → phase=End + SetBool(dashEnding, true)
LeaveDashState()  jumpBuffered → jump ｜ !groundDetected → fall ｜ moveInput.x!=0 → move ｜ 否则 idle
Exit()   清 dashStartOver/dashEnding → 水平速度清零（保留 y） → 恢复重力 → 最后 base.Exit()
```

**核心：`stateTimer < 0` 只是「判决时刻」，不是「终止时刻」。** 判决结果是「还有事要做」才退出；否则状态继续活着，等 dash_end 播完再退。

### 10.3 动画器接线（playerDash 子状态机内部）

```
Entry ─▶ Empty ─▶ Dash_Start ──[dashStartOver == true]──▶ Dash_Loop ──[dashEnding == true]──▶ Dash_End
                      │                                        │                                  │
                      └────────────[dash == false]─────────────┴──────[dash == false]─────────────┴──▶ Exit
```

- **全部不勾 Exit Time**（`Dash_End → Exit` 只留 `dash == false`）。
- `Dash_Start` / `Dash_End`：Loop Time 关，动画事件打在最后一帧（Function = `Anim_StartOver` / `Anim_EndOver`）。
- `Dash_Loop`：Loop Time 开，**上面绝对不能打动画事件**。
- Base Layer 侧：`Entry(dash == true) ─▶ playerDash`，以及 `playerDash ─▶ 各基础状态` 的出口。

### 10.4 被否定的做法（别再回头试）

- ❌ **建 `Player_DashAfterState`**：dash_end 不需要独立状态类。
- ❌ **让 `stateTimer < 0` 直接 `ChangeState`**：dash_end 就成了「状态之外」的东西。
- ❌ **用「由 `Exit()` 清理、又指望它在 `Exit()` 之后起作用」的信号**：自相矛盾，必然死锁。
- ❌ **为每段动画单独加一个动画事件函数**：已统一收拢成 `Anim_StartOver` / `Anim_EndOver`。

---

## 11. 关键约定（改代码前先看这一节）

1. **脚本当大脑，动画器当播放器**：Animator 不做时间判断，只按 C# 上传的参数播片。
2. **所有状态切换都在 `Update()` 里发生**。
3. **进/出状态的动画器 bool 自动开关**，靠 `stateName`，不要手写 `SetBool`（闸门参数除外）。
4. **状态的生命周期由脚本决定**。所以「某个动画还没播完」这种要求，必须靠**把状态留住**实现。
5. **检查器里不放运行时信号**（「当前是否在攻击」这类字段不要暴露）。同理 `currentHealth` / `isDead` 是自动属性，故意不进 Inspector。
6. **用户自己调通的动画器接线不要动，只改脚本**。
7. 变量名保留可读性，不要为了短而缩写。
8. 不要加兜底轮询 / 计时器补丁之类的「防御性代码」，会掩盖真正的问题。
9. **数据层和表现层分开**：血量只管算数和发事件，血条/闪白/音效/死亡表现全部订阅事件，不要互相 `GetComponent` 反查。
10. **伤害公式只有一个出口**：全部写在 `Entity_Stats` 里。状态类、`Entity_Combat`、`AttackData` 都不许再算一遍。
11. **「现在打第几段」只属于战斗组件的子类**：`Entity_Stats` 不知道段数，通用的 `Entity_Combat` 也不知道（基类固定返回 0）。
12. **几何判定和伤害数值分开**：`Entity_Combat` 管「打没打到、打到谁」，`Entity_Stats` 管「打多疼」。

---

## 12. 踩坑清单（每一条都真踩过）

| 坑 | 现象 | 原因 |
|---|---|---|
| clip 的 **Loop Time** 没关 | 动画事件触发时机乱套、永远等不到结尾 | 循环时 `normalizedTime` 永远到不了 1 |
| 该循环的 clip 反而**没开** Loop Time | 冲刺 loop 段只播一遍就停 | 同上，反过来 |
| 动画事件 Function 名不一致 | 人物永久定格，Console 无报错 | 事件静默失败 |
| `Entry` 的线排序靠后 | 状态进不去 | Entry 按列表顺序匹配 |
| 连线没勾 Exit Time 又没条件 | 状态不切换 | Unity 直接忽略这条线 |
| 漏了 `X → Exit` 的出口线 | 卡死在某个动画状态里 | 状态机没有出口 |
| 在 `Player.Awake()` 里 `new StateMachine()` | NullReferenceException | 和 `Entity` 里的实例不是同一个 |
| Trigger 发多了残留 | 状态莫名跳一下 | 用 Trigger 前顺手 `ResetTrigger` |
| **状态退出后才置的 flag** | 卡在 dash_end | 状态已退出，Update 不跑了 |
| **动画事件到达时 `currentState` 已换人** | flag 写进别的状态 | 事件只写 `currentState` 的字段 |
| **`(int)moveInput.x` 当方向** | 摇杆推到 0.45 以下时原地不动 | 强转是截断；用 `> 0 ? 1 : -1` |
| **`[SerializeField]` 写在属性上** | 编译通过，但 Inspector 里永远看不到 | Unity 只序列化**字段**，属性被静默忽略 |
| **血条挂在 Player 下，用 `localScale = -2` 翻转** | 血条跟着镜像、字是反的 | 改用 `transform.Rotate` 翻转 + 血条每帧写世界坐标 |
| **改了 tileset 的 PPU 但没改切片** | 瓦片只占格子一角 | PPU 必须 = 切片像素尺寸 |
| **删掉 tileset 却以为瓦片会消失** | 满屏粉红 | 粉红是**材质丢失**的占位色，tile 数据还在 |
| **段号 1~4 直接拿去索引数组** | 第 1 段用错框、第 4 段越界，判定永远是空的（**不报错**） | 段号从 1 开始、数组从 0 开始，取框要 `- 1` |
| **子类 `override Awake()` 忘了 `base.Awake()`** | 基类字段全 null，`PerformAttack()` 直接 LogError 返回 | C# 不会自动调基类 Awake，必须显式写 |
| **敌人 `GetCurrentAttackStep()` 默认返回 1** | 敌人所有攻击永久只有 70% 伤害 | 倍率表第一段是 `.7f`，默认该返回 `0` |
| **`[Range]` 加在 `Stat` 类型的字段上** | 编译通过，Inspector 里没有任何滑条或限制 | `RangeAttribute` 只认 `float` / `int`，其它类型静默忽略 |
| **翻转后判定框角度歪掉** | 朝右打得准，一转身就打空 | `eulerAngles.z` 给的是 θ，需要的是 180−θ；改用 `transform.right` |
| **`whatIsTarget` 没设层** | 攻击永久打不到任何东西，Console 一句报错都没有 | mask 为 0 时 `OverlapBoxAll` 返回空数组 |
| **主构造函数 / 构造函数写成 `public class X(...)`** | 报「主构造函数在 C#9.0 中不可用」或 CS0542 | 多写了 `class` 关键字；构造函数**没有返回值类型** |

---

## 13. 待办 / 下一步

1. **实测攻击判定**（最高优先）：代码链路已通，但场景里还没配。要做：给 Player 摆 4 个空的 `TargetCheck_1..4` 子物体 → 拖进 `Entity_Combat.targetCheck` → 填 `targetCheckSize`（全宽全高）→ 设 `whatIsTarget` 层 → 动画事件打上 `AttackTrigger` → 放一个挂 `Entity_Stats` + `Entity_Health` 的木桩验证伤害数字。
2. **元素伤害补完**：`Entity_Stats.GetElementalDamage` 里的 `totalMutiplier` 参数**从未被使用**，元素伤害目前不吃总伤倍率；「最高元素并列时退化成 `None`」那条判定也还没写。
3. **同一敌人多个 Collider 会重复结算**：`OverlapBoxAll` 每命中一个 Collider 就 `TakeDamage` 一次，需要按 `IDamagable` 用 `HashSet` 去重。
4. **修瓦片材质**：见第 9 节「问题二」。
5. **敌人打磨**：远程 / 近战 / 转阶段 / 死亡已全部实测跑通。剩下的都在 16.7 的留白里：受击硬直、巡逻、多段弹幕、掉落。
6. **受击锁定状态**：否则击退会被 `Player_MoveState` 每帧覆写。
7. **死亡之后** ✅ 已落地：死亡黑幕 / 「PRESS R TO RESTART」/ 重开场景都在 `Assets/Script/UI/GameOverSequence.cs`，做法见 17.5。
8. **VFX**：第一层已落地（残影 + 一次性特效原语 + dash 接线），见第 15 节；剩下的是一次性预制体（尘土 / 刀光）、池化、屏幕震动。
9. 待确认：`DamageEffect` 传的是**物理伤害**，如果闪白/音效需要总伤害，要改这里。
10. ~~healing 技能还没实现~~ ✅ **已落地**：`Assets/Script/SkillSystem/Skill_Healing.cs` 现在是"光环式持续回血"（HoT），按下 Q 后 `healDuration` 秒内持续回血、**不锁移动**；入口在 `Player.Update()`。做法与理由见 19.8。
11. **`Skill_Dash.cs` / `Skill_Block.cs` 是废弃空壳**：曾经做过"每个技能一个组件"的方案，已放弃（改成 Manager 直接读 SO）。这两个文件只留着防止场景里的旧组件变成 Missing Script，可以在 Project 窗口里删掉，并把 Player 上的组件 Remove。
12. **玩家受击锁定还没做**（第 6 条）：击退之后会被 `Player_MoveState` 每帧覆写，手感是"推到一半又被拉回去"。
13. **完美格挡没有"弹反收益"**：敌人没有受击硬直，所以完美格挡只能做到"不掉血 + 播特效"，打断不了敌人动作。想让格挡真正有回报，先做敌人的受击硬直状态。
14. **技能点/解锁状态不存档**：重开游戏归零。要存就 `PlayerPrefs` 存三个 bool + 一个 int。
15. ~~死亡后不能重开~~ ✅ **已修**：`GameOverSequence` 订阅 `OnDeath` 淡入黑幕，按 R / 手柄 Start 重载当前场景（重开前先把 `Time.timeScale` 复位成 1）。
16. **音效全缺**：打击、格挡、完美格挡、受伤、死亡一条都没有。

---

## 14. 给 AI 的操作约定

- 改代码前先读对应文件，不要凭本笔记的行号直接改（笔记不记行号，行号会漂）。
- 只改脚本；**动画器接线只在用户明确要求时动**，且要说明改哪条线、为什么。
- 涉及新动画状态时，提醒用户：关 Loop Time、Entry 优先级、事件方法名核对。
- 改完跑一遍 `dotnet build Assembly-CSharp.csproj`（需 `DOTNET_CLI_HOME` 指到临时目录），确认 0 错误。注意：**新加的 .cs 文件不会被这个 csproj 立即纳入**，需要 Unity 先刷新工程。
  - 新文件很多、又不想动 Unity 时，可以用临时 csproj：复制 `Assembly-CSharp.csproj`，把所有 `<Compile Include=` 行换成一行 `<Compile Include="Assets\**\*.cs" />`，写到 `_check.csproj`，构建时用 `-p:BaseIntermediateOutputPath=Temp\_checkobj\ -p:IntermediateOutputPath=Temp\_checkobj\ -p:OutputPath=Temp\_checkbin\ -p:UseCommonOutputDirectory=false`，验证完删掉临时文件。`_check.csproj` 不在 Unity 的 asmdef 体系里，只用来查语法/引用错误。
- 本文件在改动架构后应同步更新（它比任何一次对话都活得久）。
- 新会话开场先读这个文件；要动手的模块再单独读它的源文件。

---

## 15. 特效层（VFX）

### 15.1 分层

```
Entity_VFX（通用，挂在 Entity 根物体上）
   ├─ 残影     StartGhosts() / StopGhosts() / SpawnGhost()
   └─ 一次性   SpawnVFX(prefab, pos, rot, lifetime) → Instantiate + Destroy
        └─ Player_VFX（玩家专属，挂在 Player 根物体上）
             └─ PlayDashStart() / PlayDashEnd()  ← 把原语组装成「游戏事件」
```

**铁律：VFX 只负责「怎么播」，不负责「什么时候播」。** 时机由状态机或动画事件决定，
和血条 / 闪白一样属于表现层，不许反过来决策玩法。

### 15.2 接线（已接好）

```
Player.Awake() → vfx = GetComponent<Player_VFX>()
Player_DashState.Enter() → player.vfx.PlayDashStart()   （开残影 + 起步特效）
Player_DashState.Exit()  → player.vfx.PlayDashEnd()     （停残影）
```

- **谁 Start 谁 Stop**：协程是「无限循环 + 定时生成」，`Exit()` 漏调就会一直掉影子。
- `Player.vfx` 没挂组件时是 **null → NullReferenceException**，这是故意的（失败要响）。
- 起步特效槽 `dashStartEffect` 可以留空，留空就只有残影。

### 15.3 残影实现（`SpawnGhost`）

- 抓 `sr.sprite` —— 也就是**此刻正在播的那一帧**，所以不需要任何额外美术资源。
- 位置 / 旋转抄**世界值**：角色翻转是父级绕 Y 转 180°，抄旋转就等于抄了朝向。
- **缩放要取绝对值**：180° 旋转会让 `lossyScale` 变成负数，负数 × 已翻过的旋转 = 翻两次。
- `sortingOrder = 本体 - 1`，压在本体后面。
- 材质：**本体材质为 null 时不抄**（场景里精灵材质本来就缺，抄了残影也变粉红）。
- 生命周期：`FadeAndDestroy` 协程线性改 alpha，结束时 `Destroy`。

### 15.4 踩坑预判

| 坑 | 现象 | 原因 |
|---|---|---|
| 漏了 `Exit()` 里的 `StopGhosts()` | 站在地上还在掉影子 | 协程不会自己停 |
| 残影越跑越密 | 一帧几十个 Ghost | `ghostInterval` 太小或重复 `StartGhosts`（已用 `StopGhosts()` 前置挡住） |
| 残影是纯色方块 | 看不出角色轮廓 | 本体材质丢失 / `sprite` 为空 |
| 残影朝反方向 | 左右翻转时影子反了 | 别用 `localScale.x = -1` 做翻转，用 `transform.Rotate(0,180,0)`（项目已经这样了） |

### 15.5 下一步（按这个顺序做）

1. **一次性粒子**：做一个 ParticleSystem 预制体（尘土 / 爆气圈）→ 拖进 `Player_VFX.dashStartEffect`。
   粒子要 **Play On Awake + Stop Action = Destroy**，`dashStartEffectLifetime` 设成比粒子总时长略长。
2. **落地烟尘**：`Player_FallState` 里落地那一帧调 `vfx.SpawnVFX(landDust, 脚下, Quaternion.identity)`。
3. **攻击刀光**：优先用**动画事件**（`AttackTrigger` 同一帧）而不是脚本，才能精确到帧。
4. **池化**：残影目前是 `new GameObject` + `Destroy`，冲刺一多会 GC 抖动，到时改成对象池。
5. **屏幕震动 / 顿帧**：单独一个 `CameraShake`，由 `Entity_Health.OnDamaged` 订阅触发，别塞进 `Entity_VFX`。

---

## 16. 敌人（浮空远程 + 近战 + 转阶段）

### 16.1 为什么这么分层

| 决定 | 理由 |
|---|---|
| `Enemy` 持有全部状态实例，状态类**不 new StateMachine** | `stateMachine` 是 `Entity` 的属性、由 `Entity.Awake()` 创建。另 new 一个的话，`Entity` 的动画事件方法读到的是另一个空实例（`currentState == null`） |
| 攻击决策只写在 `Enemy_MoveState` | 它同时是敌人的"大脑"。以后加第三种攻击，只改这一处，不用碰其它状态的转移条件 |
| 转阶段检查写在基类 `EnemyState.Update()` | 写一次，所有状态自动生效（含"被打的时候突然转阶段"） |
| 攻击状态只做三件事：播动画 / 到点出手 / 播完回 Move | 和玩家 `Player_BasicAttackState` 一个思路，别在攻击状态里再做决策 |
| 近战伤害走动画事件，远程出手也走动画事件 | 近战 `AttackTrigger`、远程 `ThrowTrigger`，都是"动画播到那一帧才生效"，改动画节奏不需要改代码。代价是 `AnimationEventReceiver` 多了两个入口方法 |

### 16.2 状态流转

```
idle ──看见玩家──→ move ──太近──→ melee ──播完──→ move
                      │──够得着──→ throw ──播完──→ move
                      └──超出视野──→ idle
任意状态 ──血量 ≤ 50%──→ phaseChange ──播完──→ idle（phase=2，冷却变短）
任意状态 ──血量 = 0 ──→ die ──播完 + 延迟──→ 销毁
```

- `die` 一旦进入就不会再出去，不需要跟别的状态抢。
- `phaseChange` 只触发一次：`Enter()` 立刻消费掉 `phaseTwoPending`，`phase` 到 `Exit()` 才改成 2。

### 16.3 转阶段为什么分 Enter / Exit 两个时刻

- `Enter()`：关掉 `phaseTwoPending` + 打开 `invulnerable`（演出期间不吃伤害，否则可能被一刀打死）、定住不动。
- `Exit()`：才 `phase = 2` 并改 `attackCooldown`。
- 分开的意义：让"演出中"和"已进入二阶段"是两个明确不同的时刻。如果 Enter 里就改 `phase`，基类那句 `if (phase != 1) return;` 会立刻失效，看起来也没问题，但状态机里就没有任何地方能知道"这只是一个过场"了。

### 16.4 投掷物为什么只拿三个数

- `Enemy_Launcher.Throw(dir)` 里用 `AttackData`（和近战、玩家攻击同一条公式）算一次，把 `physical / elemental / element` 塞给飞行物。
- 飞行物命中时直接 `damagable.TakeDamage(...)`，**自己不认识 `Entity_Stats`**。好处：以后改数值表、加装备、加抗性穿透，都只改一个地方。
- `owner` 用来排除打到自己（`other.transform.IsChildOf(owner)`，因为敌人身上有多个碰撞体）。
- 命中任何东西都销毁；`spent` 防止一次穿两个碰撞体结算两次。

### 16.5 浮空敌人的坑

| 坑 | 现象 | 原因 / 解法 |
|---|---|---|
| 用 `IsGroundDetected()` 做判断 | 永远为 true | `groundCheck` 指向根物体自身，射线长度 0.1 → 从中心往下 0.1 就"着地"了。**飞行敌人不要用地面检测** |
| 忘了关重力 | 敌人一路掉到地板上 | `isFlying = true` 时 `Enemy.Awake()` 里已经把 `gravityScale` 设 0 |
| 悬停用 `AddForce` | 越飘越高 / 抖 | 用 `HoverVelocity()`（速度正弦），速度可控不会累积 |
| 用 `facingDir` 判断朝向 | 出招方向反了 / 概率性反 | 转身是 `SetVelocity → HandleFlip` 干的，同一帧里可能还是旧值。一律用 `DirToTarget()` 现算 |
| `spawnOffset` 不镜像 | 朝左扔时飞行物从背后冒出来 | `offset.x *= dir`（`Enemy_Launcher` 里已经写了） |
| Animator 里少了 bool 参数 | 状态切不过去，Console 报 `Parameter 'xxx' does not exist` | `EntityState` 用 `stateName` 字符串直接 `SetBool`，**参数名必须和 new 状态时传的字符串一模一样** |
| 攻击动画没挂 `Anim_EndOver` / `ThrowTrigger` | 敌人卡在攻击状态不动，或扔不出东西 | 状态里留了兜底超时（melee / throw 1.2 秒，die / phaseChange 1.5 秒）；`Enemy_ThrowState.Exit()` 里若一次都没扔会打 warning，这就是"动画事件没挂"的提示 |

### 16.6 接下来在 Unity 里做的事（按顺序）

1. **建层和 Tag**：新建 `Enemy` 层 → 敌人预制体设成这层；敌人身上的 `Entity_Combat.whatIsTarget` 勾 `Player`；玩家的 `Entity_Combat.whatIsTarget` 勾 `Enemy`。
2. **搭敌人预制体**（根物体挂这些）：`Enemy` + `Entity_Stats` + `Enemy_Health` + `Entity_Combat` + `Enemy_Launcher` + `Rigidbody2D`（Gravity 0、Freeze Rotation Z）+ 一个 Collider2D + `HealthBarUI`（Target 留空自动绑）。子物体 `Animator` 挂 Animator + SpriteRenderer + `AnimationEventReceiver`。
3. **填数值**：`Entity_Stats.offense.physicalDamage` / `defense.maxHp` 之类，`Enemy` 上的 `sightRange` / `keepDistance` / `meleeRange` / `throwRange` / `attackCooldown`。
4. **做 Animator**：idle / move / attack / throw / phaseChange / die 六个 clip，**Bool 参数名必须叫 `idle` / `move` / `attack` / `throw` / `phaseChange` / `die`**；attack / throw / phaseChange / die 关掉 Loop Time，并挂动画事件：attack 出手那一帧 `AttackTrigger`、throw 松手那一帧 `ThrowTrigger`、四段都在最后一帧 `Anim_EndOver`。
5. **做投掷物预制体**：`Enemy_Projectile` + `Rigidbody2D`（Body Type = Dynamic、Gravity = 0、Collision = Trigger）+ CircleCollider2D（Is Trigger）。拖到 `Enemy_Launcher.projectilePrefab`。
6. **配 `spawnOffset`**：让飞行物从手里冒出来，不是从身体中心。
7. **测试**：放一个敌人 → 玩家进视野看它是否靠近/后撤 → 贴脸看近战是否掉血 → 站远看投掷物是否飞过来并掉血 → 打它到 50% 看是否定住变身且不吃伤害 → 打死看是否播动画并销毁。

### 16.7 明确留白（现在没做，不是忘了）

- 受击硬直 / 被击退的状态（现在挨打只会闪白，敌人该动还是动）。
- 巡逻（现在只在原地悬停，没有玩家就发呆）。
- 多段投掷、弹幕、预判走位。
- 死亡掉落 / 经验。
- 空壳里的 `// TODO` 注释就是留给你的扩展点：`Enemy_MoveState.Update`（加行为）、`Enemy_ThrowState.Throw`（改成扇形三发）、`Enemy_DeathState.Enter`（死亡特效）。

---

## 17. 死亡流程（玩家 + 敌人）

### 17.1 两条路线：轮询 vs 推送

| | 老师的写法（推送） | 本项目的写法（轮询） |
|---|---|---|
| 触发点 | `Entity_Health.Die()` 里调 `entity.EntityDeath()` | 状态机每帧问一句 `health.isDead` |
| 基类要加什么 | `public virtual void EntityDeath()` | 不用改基类 |
| `Entity_Health` 知道状态机吗 | 知道（在血量里调虚方法） | 不知道（只置 `isDead` + 发 `OnDeath`） |
| 时机 | 伤害结算的调用栈里立刻切状态 | 最近的一次 `Update`，实际同帧 |
| 副作用 | 回调里 `ChangeState` 会让当前状态的 `Exit()` 在自己的调用栈里执行 | 需要 `!= deadState` 守卫防重复进入 |

两者读的是**同一份数据**（`Entity_Health.isDead`）：血量永远是唯一权威，区别只是"谁去读、什么时候读"。想切到推送那套，改动清单见 17.6。

### 17.2 玩家：入口为什么在 `Player.Update()`，而不是 `PlayerState.Update()`

`Assets/Script/Player/Player.cs`：

```csharp
protected override void Update()
{
    base.Update();          // Entity.HandleCollisionDetection()
    if (health != null && health.isDead && stateMachine.currentState != deadState)
        stateMachine.ChangeState(deadState);
    stateMachine.Update();
}
```

三条理由，缺一个就会出 bug：

1. 所有状态类的 `Update()` 只能从 `stateMachine.Update()` 进去，放在它前面 = 一次覆盖全部状态，且旧状态这一帧根本没机会跑。
2. 若写在 `PlayerState.Update()` 里，子类 `base.Update()` 之后的代码照样执行（**`return` 只退出基类方法，不退出子类**），`Idle/Move/Dash` 会立刻把死亡状态覆盖掉。要给 9 个子类逐个加 `if (stateMachine.currentState != this) return;` 才能防住。
3. `currentState != deadState` 不能省：`ChangeState` 没有同状态保护。

`Assets/Script/Player/PlayerStates/Player_DeadState.cs` 只做三件事（`Enter()`）：`input.Disable()`、`player.SetVelocity(0f, rb.linearVelocity.y)`、`rb.excludeLayers = LayerMask.GetMask("Enemy")`。`Update()` 故意为空 —— 不调 `base.Update()`，避开 `PlayerState` 里的冲刺入口。

**尸体绝不能 `rb.simulated = false`**：死于半空时会停在天上。要"躺地上"就保留物理，让重力把它摔下来。

### 17.3 敌人：玩家死了就收手

```csharp
// Assets/Script/Enemy/Enemy.cs
private Player targetPlayer;    // Start 里 GetComponent<Player>() 存一份
public bool TargetIsDead => targetPlayer != null && targetPlayer.health != null && targetPlayer.health.isDead;

// Assets/Script/Enemy/EnemyStates/EnemyState.cs —— 和"自己死亡""转阶段"并排的第三个决策点
if (enemy.TargetIsDead && stateMachine.currentState != enemy.idleState)
{
    stateMachine.ChangeState(enemy.idleState);
    return;
}
```

`Assets/Script/Enemy/EnemyStates/Enemy_IdleState.cs` 里还要配一句 `if (enemy.TargetIsDead) return;`，否则 idle 会按"目标还在视野里"把它推去 move，和上面那句**每帧来回打乒乓球**。

### 17.4 玩家死亡的手动接线（Unity 里）

`Player.cs` 里传的状态名是 `"dead"`：`new Player_DeadState(this, stateMachine, "dead")`。所以：

1. `Assets/Animation/AnimationController/Player.controller` 加 Bool 参数 `dead`
2. 新建状态 `playerDead`，Motion = `Assets/Animation/Player/playerDead.anim`（关 Loop Time）
3. **Any State → playerDead**，条件 `dead == true`；不勾 Has Exit Time、不勾 Can Transition To Self、Duration = 0
4. 不用连回去，死了就停在那里

`EntityState.Enter()` 用的是 `anim.SetBool(stateName, true)`，**参数名必须和 `new` 状态时传的字符串完全一致**，写错是静默失败（不会报错，状态就是不过去）。

### 17.5 死亡 CG / 重开场景（✅ 已落地）

实现在 `Assets/Script/UI/GameOverSequence.cs`。`Player_DeadState` 只管"停下、躺下"，演出交给订阅 `OnDeath` 的独立组件（`Assets/Script/Entity/Entity_Health.cs` 里有 `public event Action OnDeath`）。

九个关键决定，每个都对应一个坑：

1. **重载场景，不做原地满血复活**：原地复活要手动还原 `input.Enable()`、状态机、敌人仇恨、技能冷却、无敌帧，少还原一样就是个难查的 bug（最常见：复活瞬间又被砍死，或者死亡状态永远出不去）。`LoadScene` 直接把场景重建，天然干净。
2. **自举，不用去 Canvas 上挂组件**：`[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]` 里 `new GameObject("[GameOverSequence]").AddComponent<GameOverSequence>()`，场景里已有实例就跳过。这个项目已经有过"忘了把 UI 拖到 Player 槽位导致 Tab 静默失灵"的历史，能少一步拖拽就少一个坑。想改成手动挂：删掉 `Bootstrap()`，在场景里放个空物体挂上即可。
3. **订阅放在 `Start`，不是 `Awake`**：`player.health` 是 `Entity.Awake()` 里才赋值的，两个物体的 Awake 执行顺序不定，在 Awake 里订阅可能拿到 null。
4. **按键直接问设备**：`Keyboard.current.rKey.wasPressedThisFrame`，不走 `PlayerInputSet` —— `Player_DeadState.Enter()` 里已经 `input.Disable()`，走那条路永远收不到按键。
5. **重开前必须 `Time.timeScale = 1f`**：以后加了命中顿帧 / 死亡慢动作，timeScale 可能停在 0 或 0.2，不还原的话重开之后整局都是慢放。
6. **界面用代码搭**（`BuildOverlay()`）：Canvas + 黑幕 + TMP 文字，不依赖预制体，拷到别的场景也能跑。想换成手摆的界面，把这一段换成 `[SerializeField]` 引用即可。注意：默认 `LiberationSans SDF` **没有汉字**，标题文字必须写英文，否则显示成方块。
7. **重开键走输入资产，代码里不写死键位**：`Assets/InputSystem/PlayerInputSet.inputactions` 里新增 action map `UI` + action `ResetGame`（绑 R）。`GameOverSequence` 用**自己 `new` 的一份 `PlayerInputSet` 实例**，只 `Enable` UI map，`OnDestroy` 里 `Dispose()`。为什么不用 Player 那份共用实例：死亡时若用了 asset 级的 `input.Disable()`，UI map 会被一起关掉，重开键正好卡在最需要它的时候失灵。所以做了双保险 —— ① 独立实例只开 UI map；② `Player_DeadState.Enter()` 里的 `input.Disable()` 改成 `input.Player.Disable()`（只停玩法 map，死亡状态本来就不该关闭整个资产）。屏幕提示文字用 `GetBindingDisplayString()` 读出来，改键位时界面自动跟着变。
8. **R 键随时可重开**（不只在死后），死亡后 0.8 秒内无效（看清自己怎么死的，也防手滑）。不想要"活着也能重开"就关掉 `restartWhenAlive`。
9. **必须 `DontDestroyOnLoad`，并在 `sceneLoaded` 里重新绑玩家**（这是实测踩出来的坑）：`[RuntimeInitializeOnLoadMethod]` 只在**游戏启动时的第一次场景加载后**跑一次，`LoadScene` 之后**不会重跑**。所以自举出来的物体如果跟着场景一起被销毁，就出现两个症状：① 第一次重开后按重开键再也没反应 ② 重开后的第二局死了也不出黑幕 —— 其实是同一个原因。正确做法是 `DontDestroyOnLoad(go)` + 订阅 `SceneManager.sceneLoaded`，在回调里重新 `FindAnyObjectByType<Player>()` 并订阅 `OnDeath`，同时把 `isDead`、`isRestarting`、黑幕 alpha 全部归零（`isRestarting` 忘了清零同样会让重开键永久失效）。

为什么单独一个组件：状态类不是 MonoBehaviour，跑不了协程；淡入淡出、跳过、`SceneManager.LoadScene` 都属于 UI / 剪辑层。**如果用静态事件（老师的 `OnPlayerDeath`），每个订阅方都要在 `OnDestroy` 退订。**

### 17.6 以后想切到"虚方法推送"的改动清单（现在没做）

1. `Assets/Script/Entity/Entity.cs` 加 `public virtual void EntityDeath() { }`（建议 body 里打一句 `Debug.LogWarning`，防止子类忘 `override` 时静默无反应）
2. `Assets/Script/Entity/Entity_Health.cs` 的 `Die()` 末尾加 `if (entity != null) entity.EntityDeath();`
3. `Player` / `Enemy` 各自 `public override void EntityDeath()` 切状态，然后删掉 17.2 / 17.3 里那几行轮询

C# 要点：`Entity_Health.entity` 的**声明类型**是 `Entity`，但**运行时指向** `Player` / `Enemy` 实例，`entity.EntityDeath()` 按对象真实类型派发（`callvirt`）。子类必须 `override`；写成 `new` 就是"隐藏"，通过 `Entity` 引用调用只会进基类的空实现 —— 不报错、不警告。`base.EntityDeath()` 也不会自动执行，子类要自己写。

---

## 18. 格挡 block（四段动画 + 完美/普通双判定）

### 18.1 一个状态类，四个阶段

`Assets/Script/Player/PlayerStates/Player_BlockState.cs`（225 行）**不是**四个状态类，而是照抄 dash 的做法：**一个 `Player_BlockState` + 内部 `blockPhase`**。

```csharp
private const int PhaseStart    = 0;   // 前摇：玩家不能取消
private const int PhasePose     = 1;   // 按住 Q 的循环姿势
private const int PhaseBlocking = 2;   // 挨打后播的受击动画
private const int PhaseEnd      = 3;   // 后摇：玩家不能取消，且这段时间不格挡
```

为什么不做成 `Player_BlockStartState` / `Player_BlockPoseState` …… 四个类：四段之间每帧都要互相判断"现在该去哪一段"，拆成四个类会变成四个类互相 `ChangeState`，`Enter/Exit` 高频执行，还共享 `blockEnterTime`、`wasHit`、`hadPerfectBlock` 这些"整次格挡才有意义"的字段。

`stateName` 传的是 `"isBlock"`（`Player.cs` 里 `new Player_BlockState(this, stateMachine, "isBlock")`），由 `EntityState.Enter/Exit` 自动开关这个 Bool。**动画器只认这一个信号**：脚本什么时候 `Exit()`，动画器什么时候出 block 子状态机。

### 18.2 动画器接线（当前状态，已实测）

`Assets/Animation/AnimationController/Player.controller`，参数 5 个：

| 参数 | 类型 | 谁写的 |
|---|---|---|
| `isBlock` | Bool | `EntityState.Enter/Exit`（= stateName） |
| `blockStartOver` | Bool | `Player_BlockState.GoPose()` 置 true（start 播完） |
| `blockSuccess` | **Trigger** | `GoBlocking()`，受击动画，也是"从头重播"的唯一手段 |
| `blockBackToPose` | Bool | `GoPose()` 置 true（受击播完回姿势） |
| `blockOver` | Bool | `GoEnd()` 置 true（该收尾了） |

block 子状态机的出线（**顺序不能乱**，Unity 按列表顺序取第一条满足的）：

```
playerBlock_Start : [1]→Block [blockSuccess]
                    [2]→Pose  [blockStartOver]
                    [3]→EXIT  [isBlock == false]
                    [4]→End   [blockOver]

playerBlock_Pose  : [1]→Block [blockSuccess]
                    [2]→End   [blockOver]
                    [3]→EXIT  [isBlock == false]

playerBlock_Block : [1]→Block 自环 [blockSuccess]   ← 受击时再挨一刀：从头重播
                    [2]→End   [blockOver]
                    [3]→Pose  [blockBackToPose]
                    [4]→EXIT  [isBlock == false]

playerBlock_End   : [1]→EXIT [isBlock == false]
```

规则：**所有 block 的线 Has Exit Time 取消勾选、Transition Duration = 0**。用动画事件推进，不用 exit time —— 两者同时存在会互相抢。

Base Layer 的 Entry 顺序：`isBlock → move → jumpFall → attacking → dash → wallSlide → jumpAttack → isDead`（`isBlock` 排第一，优先级最高）。

clip 动画事件：`playerBlock_Start.anim` 末帧 `Anim_StartOver`；`playerBlock_Block.anim` 末帧 `Anim_EndOver`；`playerBlock_End.anim` 末帧 `Anim_EndOver`。**`playerBlock_Pose.anim` 绝对不能挂事件** —— 它是循环 clip（`m_LoopTime: 1`），挂上去会每秒触发一次，被当时活跃的阶段吃掉，极难查。

### 18.3 `Update()` 的判决顺序

```csharp
if (wasHit)                       // ① 受伤优先：否则这帧刚挨打，下帧就把 start 播完、受击动画丢了
{
    wasHit = false;
    if (blockPhase != PhaseEnd)   // 后摇里挨打根本没被挡住，不该播受击
    {
        GoBlocking();
        return;
    }
}

switch (blockPhase)               // ② 阶段推进
{
    case PhaseStart:    if (animStartOver) { ... GoPose() 或 GoEnd() }
    case PhasePose:     if (!blockWasPressed) GoEnd()
    case PhaseBlocking: if (animEndOver)   { ... GoPose() 或 GoEnd() }
    case PhaseEnd:      if (animEndOver)   { ... LeaveBlockState() }
}
```

`onEndOver` 语义统一读作"**当前这一段播完了**"，读完立刻清零（`animEndOver = false`）。三个阶段可以共用一个事件名，因为阶段互斥 + 消费即清零。

`LeaveBlockState()` 按"本该在的状态"收尾：`!groundDetected` → `fallState`；`moveInput.x != 0` → `moveState`；否则 `idleState`。

### 18.4 完美窗口：纯时间，和动画无关

```csharp
public bool IsBlocked => blockPhase == PhaseStart || blockPhase == PhasePose || blockPhase == PhaseBlocking;

public bool IsPerfectBlock => IsBlocked && Time.time - blockEnterTime <= player.perfectBlockWindow;
```

- `IsBlocked`：**start / pose / blocking 三阶段都算能挡**；**end 后摇不算**（故意的惩罚窗口）
- `IsPerfectBlock`：从 `Enter()` 记的 `blockEnterTime` 起算，走了 `perfectBlockWindow`（默认 0.2）秒之内都算完美 —— **即使已经进了 pose，甚至正在播受击动画**，只要时间没到仍然是完美

用户明确要求过这一点："完美窗口不绑在 start 动画里，要按按 Q 进入 block 状态起的 float 时间算"。

**已知副作用**（没解决，属于设计取舍）：按住 Q 不放永远不会 `Exit()`，也就永远不会进冷却；窗口开到 0.5 以上等于半个无敌。窗口也不会被"格挡成功"重置。

### 18.5 伤害判定写在哪：`Player_Health.TakeDamage`

`Assets/Script/Player/Player_Health.cs`：

```csharp
public override bool TakeDamage(float damage, float elementalDamage, ElementType element, Transform damageDealer)
{
    if (isDead) return false;

    if (player != null && player.IsInBlockState)
    {
        Player_BlockState block = player.blockState;

        if (block.IsPerfectBlock)                 // 完美：一点血不掉
        {
            block.NotifyBlockedHit(true);
            player.vfx.PlayPerfectBlock();
            return false;                         // 不走 base：不扣血、不闪红、不击退、也不进 1 秒无敌
        }

        if (block.IsBlocked)                      // 普通：照扣，只是打折
        {
            block.NotifyBlockedHit(false);
            damage *= player.blockDamageMultiplier;
            elementalDamage *= player.blockDamageMultiplier;
            hitWasBlocked = true;
            bool result = base.TakeDamage(damage, elementalDamage, element, damageDealer);
            hitWasBlocked = false;
            return result;
        }
    }

    return base.TakeDamage(damage, elementalDamage, element, damageDealer);
}
```

**为什么不写在另外两个钩子里**（这两个都是真踩过的坑）：

| 候选 | 为什么不行 |
|---|---|
| `AttackEvaded()` | 无参数、返回 bool，**只能"整刀免掉"**。区分不了完美/普通，也改不了伤害数字 |
| `DamageEffect(dealer, damage)` | 在**扣血之后**才调，改不了已经扣掉的血 |

普通格挡分支走 `base.TakeDamage(...)`，所以**伤害公式仍然只有 `Entity_Stats` 一个出口** —— 这里只把打进来的数字改小。

`DamageEffect` 里靠 `hitWasBlocked` 分流：

```csharp
if (hitWasBlocked)
{
    // 只给一点点无敌，挡住同一刀剩下的 Collider（同一敌人多 Collider 会重复结算）
    invincibleUntil = Time.time + blockInvincibleDuration;   // 0.15s
    return;                                                  // 不击退、不闪红
}
```

**必须给小无敌**：否则一刀命中两个 Collider 会被算两遍伤害（15.7 那条待办在玩家侧就是这么绕过去的）。

`NotifyBlockedHit(bool perfect)` 只做记账（`wasHit = true`、`hadPerfectBlock = true`），真正切阶段在下一次 `Update` 里统一判断 —— 伤害结算发生在敌人的碰撞回调里，那里不能直接改玩家状态。

### 18.6 入口与参数

入口在 `Assets/Script/Player/PlayerStates/PlayerState.cs`（所有状态共用，所以任何状态都能起手）：

```csharp
if (input.Player.Block.WasPressedThisFrame()
    && stateMachine.currentState != player.blockState          // 必须有：ChangeState 没有同状态保护
    && player.groundDetected                                    // 先只允许地面格挡
    && (stateMachine.currentState == player.idleState || stateMachine.currentState == player.moveState)
    && Player_SkillManager.CanUseBlock                          // 解锁 + 冷却
    )
```

参数（`Assets/Script/Player/Player.cs`）：

| 参数 | 默认 | 说明 |
|---|---|---|
| `perfectBlockWindow` | 0.2 | 按下 Q 之后多少秒内挨打算完美 |
| `blockDamageMultiplier` | 0.4 | 普通格挡吃多少伤害 |
| `blockInvincibleDuration` | 0.15 | 格挡吃刀后的微量无敌（在 `Player_Health` 上） |
| `blockData.cooldown` | 0.2 | 格挡冷却，在 `Assets/SkillData/block技能基础数值.asset` 里 |

### 18.7 冷却：完美格挡免冷却

`Exit()` 里：

```csharp
if (hadPerfectBlock) Player_SkillManager.ResetBlockCooldown();   // 奖励：随打随挡
else                 Player_SkillManager.StartBlockCooldown();  // 防狂点
```

从 `Exit()` 算而不是 `Enter()`，理由和 dash 相同：整段动画（0.1875+pose+N 秒）会把短暂冷却整段盖住。

### 18.8 完美格挡 VFX

`Assets/Script/Player/Player_VFX.cs`：`perfectBlockEffect`（预制体）、`perfectBlockEffectLifetime`（1 秒）、`perfectBlockPoint`（Transform）、`perfectBlockOffset`（Vector2）。

```csharp
Transform parent = perfectBlockPoint != null ? perfectBlockPoint : transform;
GameObject effect = Instantiate(perfectBlockEffect, parent);          // 当子物体生成 → 跟人物走
effect.transform.localPosition = new Vector3(perfectBlockEffectOffset.x, perfectBlockEffectOffset.y, -0.05f);
effect.transform.localRotation = Quaternion.identity;                  // z=-0.05：同 Sorting Order 时 z 小的画在上面
Destroy(effect, perfectBlockEffectLifetime);
```

- **位置调节**：`perfectBlockOffset` 的 y 调高就到胸口/头顶；Unity 里在 Player 下建空物体 `VFX_PerfectBlock`、Reset 后把 `Position.y` 设到 1.2 左右，拖进 `Perfect Block Point`
- **"新的顶掉旧的"**：类里存 `perfectBlockInstance`，每次生成前先 `Destroy` 上一个，所以连续两次完美格挡在前一次的 1 秒生命周期内不会叠着
- 用 `sr.transform.position` 会在人物腹部（`sr` 是动画器子物体，轴心在身体中部）；用世界坐标生成的特效不跟人物走

### 18.9 坑清单

1. **controller 改完必须 Ctrl+S**（Project 窗口选中 controller 再按），否则代码读到的还是空子状态机
2. **漏掉 `isBlock == false → EXIT`** 会卡在某一帧永远出不来
3. **Trigger 残留**：`blockSuccess` 不会自动消费，`Exit()` 里必须 `ResetTrigger`，否则下次举盾会凭空播一遍受击
4. **进 `GoBlocking()` 之前要清掉三个出线 bool**，否则 `pose→block` 那一帧会被它们抢着转走，受击动画一帧都播不出来
5. **`start→pose` 排在 `start→end` 前面**，所以 `GoEnd()` 必须把 `blockStartOver` 清掉，否则会转去 pose
6. **`Player_Health` 上不要再挂 `Entity_Health`**，否则两套血量
7. **Pose 期间每帧 `SetVelocity(0, rb.linearVelocity.y)`**，否则保留进入格挡前的跑步速度会滑走；只清水平，别清 y（空中会挂住）
8. `ChangeState` 没有同状态保护，入口那句 `currentState != blockState` 不能省

---

## 19. 技能系统 + 技能树 UI

### 19.1 四层分工（单向依赖）

```
Skill_DataSO         纯数据：标识、名字、描述、图标、点数、冷却
      ↓
Player_SkillManager  唯一真相：解锁了没 / 还剩几点 / 冷却好了没 / 三个 SO 都在这
      ↓
UI_TreeNode          一个格子：把数据抄到屏幕上 + 接鼠标事件
      ↓
UI_SkillTree         整个面板：开关 + 把整棵树刷一遍 + 显示技能点
```

`UI_ToolTip`（抽象基类）→ `UI_SkillToolTip`（技能提示框）是独立的一条：节点只负责说"帮我显示这个 SO"，位置由提示框自己算。

**设计原则**：状态只有一份（在 Manager 里），UI 全部是"算出来的"；逻辑层不认识表现层（Manager 里没有一行 `using UnityEngine.UI`）。

### 19.2 `Skill_DataSO` 的字段语义

`Assets/Script/SkillSystem/Skill_DataSo.cs`：

| 字段 | 含义 |
|---|---|
| `skillType`（`SkillType`） | **归属哪条技能线**。当前三个节点全是 `Dash` |
| `upgradeType`（`SkillUpgradeType`） | **身份**。`None` = 基础技能本身；`Block` / `Healing` = 升级 |
| `skillName` / `description` / `icon` | 显示用 |
| `costPoint` | 解锁消耗 |
| `cooldown` | **技能冷却秒数（唯一来源）** |

当前三个资产（`Assets/SkillData/`）：dash = (Dash, None, 0.1)；block = (Dash, Block, 0.2)；healing = (Dash, Healing, 3)。

⚠️ 判断顺序必须是**先 `upgradeType` 再 `skillType`**：

```csharp
switch (data.upgradeType)
{
    case SkillUpgradeType.Block:   return blockUnlocked;
    case SkillUpgradeType.Healing: return healingUnlocked;
}
return IsSkillUnlocked(data.skillType);   // upgradeType == None → 基础技能
```

反过来先判 `skillType` 的话，block/healing 的 `skillType` 也是 `Dash`，会被误判成"基础 dash 已解锁"，于是点它们永远提示"已经解锁过了"（真踩过）。

### 19.3 `Player_SkillManager`：账本 + 数据 + 冷却

`Assets/Script/SkillSystem/Player_SkillManager.cs`，挂在场景里的一个**空物体**上（和 Player 分开）。

```csharp
public static Player_SkillManager skillManager;      // Awake 里 = this，全局唯一入口

public Skill_DataSO dashData, blockData, healingData; // 三个 SO（Inspector 里拖）
public int skillPoint = 5;
public bool dashUnlocked = true, blockUnlocked, healingUnlocked;
public float dashReadyTime, blockReadyTime;           // 运行时冷却时间点
```

静态成员（外面直接用，不用每处判空）：

| 成员 | 作用 |
|---|---|
| `DashUnlocked` / `BlockUnlocked` / `HealingUnlocked` | 解锁状态，管理器不在场景时返回 false |
| `DashCooldown` / `BlockCooldown` | `dashData.cooldown` / `blockData.cooldown`，SO 没配返回 0 |
| `CanUseDash` / `CanUseBlock` | 解锁 **且** `Time.time >= xxxReadyTime` |
| `StartDashCooldown()` / `StartBlockCooldown()` | `xxxReadyTime = Time.time + xxxCooldown` |
| `ResetDashCooldown()` / `ResetBlockCooldown()` | 清零（完美格挡的奖励） |
| `IsUnlocked(Skill_DataSO)` | 给 UI 节点刷新用 |
| `TryUnlock(Skill_DataSO)` | **唯一会改状态的地方**：判 0 空数据 / 1 已解锁 / 2 点数不够 / 3 前置没解锁，然后扣点记账，返回 bool |

`TryUnlock` 每条失败原因都打 `Debug.Log` —— 查"为什么点了没反应"就看 Console。

### 19.4 冷却为什么从 `Exit()` 算

```
Enter() ── 整段动画 ── Exit() ── 冷却 ── 下次可 Enter()
```

从 `Enter()` 算的话，技能本身的动画时长会把短暂冷却整段盖住，永远轮不到它生效。dash 和 block 都遵守这条。

dash：`Assets/Script/Player/PlayerStates/Player_DashState.cs` 的 `Exit()` → `Player_SkillManager.StartDashCooldown()`。
格挡：完美 → `ResetBlockCooldown()`，否则 `StartBlockCooldown()`（见 18.7）。

### 19.5 技能树 UI

**`UI_SkillTree`**（挂面板根物体，58 行）：

```csharp
public bool IsOpen => gameObject.activeSelf;
public void Toggle() => gameObject.SetActive(!IsOpen);
public void Open() / Close()
private void OnEnable() => RefreshPointText();        // 每次打开刷点数
public void RefreshPointText()                        // "技能点：N"，留空自动找 TMP
public void RefreshAllNodes()                         // 挨个 Refresh()
```

**初始关闭不写在代码里**：在 Hierarchy 里把根物体取消勾选即可（写了 `Awake` 里 `SetActive(false)` 反而会和"代码打开"打架）。

**Tab 键不在它身上**，在 `Assets/Script/Player/Player.cs` 的 `Update()` 里：

```csharp
if (input.Player.SkillTree.WasPressedThisFrame() && ui != null && ui.skillTree != null)
    ui.skillTree.Toggle();
```

理由：面板关着的时候它自己的 `Update` 不跑，**它没能力把自己打开**；而且死亡状态不跑 `PlayerState.Update()`，放在 Player 里死了也能按。

**`UI_TreeNode`**（288 行）只做两件事：抄数据显示、接鼠标事件。

| 时机 | 干什么 |
|---|---|
| `Awake()` | `ui = GetComponentInParent<UI>()` |
| `OnEnable()` | `Refresh()` |
| `OnValidate()` | `Refresh()`（编辑器里改 Data 立刻看到效果） |
| `OnPointerEnter` | `tip.Show(skillData, tooltipAnchor != null ? tooltipAnchor : (RectTransform)transform)` |
| `OnPointerExit` | `tip.Hide()`，找不到提示框就兜底 `UI_ToolTip.Current.Hide()` |
| `OnPointerDown` | `UnLock()` |

`Refresh()` 是"数据 → 显示"的唯一出口：

```csharp
if (Player_SkillManager.skillManager != null)
    isUnlocked = Player_SkillManager.skillManager.IsUnlocked(skillData);   // 以账本为准
isLocked = !isUnlocked && !CanUnlockByTree();                              // 被卡住是算出来的
skillName = skillData.skillName;  skillCost = skillData.costPoint;  skillIcon.sprite = skillData.icon;
skillIcon.color = isUnlocked ? unlockedTint    // 白 = 已解锁
                 : isLocked  ? blockedTint     // 暗红 = 被前置/互斥锁死
                             : lockedTint;     // 灰 = 能点
```

`UnLock()` 四道闸：`skillData == null` → `isUnlocked`（已解锁）→ `IsConflicted()`（互斥）→ `IsMissingNeeded()`（前置）→ `manager.TryUnlock()`（点数）。成功后 `ui.skillTree.RefreshAllNodes()` + `RefreshPointText()`，否则只 `Refresh()` 自己。

**互斥为什么必须双向判定**：`conflictNodes` 是手拖的数组。如果只配一边，就会出现"点 A 挡 B，点 B 不挡 A"，玩家靠点单就能把两个都拿了。所以判定是：

```csharp
if (Contains(conflictNodes, other) || Contains(other.conflictNodes, this))
    return true;
```

**我写的 或 对方写的，只要一条成立就算互斥** —— Inspector 里只配一边也是对的。

`IsNodeUnlocked(node)` 优先问 Manager（唯一真相），问不到才看节点自己的 `isUnlocked` —— 编辑器里没管理器，靠 Inspector 手勾的值预览颜色。

`AllNodes()` 用 `ui.skillTree.GetComponentsInChildren<UI_TreeNode>(true)` —— **`true` 不能省**（面板开局禁用，不给 true 返回空数组 → 互斥静默失效，不报错也不生效，最难查）。

### 19.6 提示框

`Assets/Script/UI/UI_ToolTip.cs`（抽象基类）+ `UI_SkillToolTip.cs`（技能提示框）+ `UI.cs`（`public UI_SkillToolTip skillToolTip`，`Awake` 里 `GetComponentInChildren<UI_SkillToolTip>(true)`）。

- `ShowAt(RectTransform anchor)`：`SetActive(true)` → `FillContent()` → `RebuildLayout()`（TMP `ForceMeshUpdate()` + `LayoutRebuilder.ForceRebuildLayoutImmediate`）→ `PlaceAt(anchor)` → `Current = this`
- `PlaceAt` 以**节点**为参照（不是鼠标坐标，否则同一节点不同进入点位置会抖）：默认放节点右侧 `anchorRect.xMax + offset.x`、顶对齐 `anchorRect.yMax + offset.y` → 右边放不下翻左边 → 下面放不下上提 → `Mathf.Clamp` 夹进 `screenPadding`
- 坐标系：`GetWorldCorners` + `RectTransformUtility.WorldToScreenPoint` + `ScreenPointToLocalPointInRectangle` 得到节点在 Canvas 局部的 `Rect`，最后 `SelfRect.position = canvasRect.TransformPoint(target)`
- **遮挡**：`ShowAt` 里 `SelfRect.SetAsLastSibling()` 保证画在最上面
- **坑**：面板开局禁用时 `Awake` 不跑，而 `SetActive(true)` 会**同步触发 `Awake`** —— 如果 `Awake` 里调 `Hide()`（= `SetActive(false)`），第一次悬停会立刻被自己关掉。现在的解法是拆出幂等的 `Init()` + `activatingForShow` 标志：`Awake` 里 `Init(); if (!activatingForShow) Hide();`

### 19.7 中文字体（TMP 点阵图集）

用 **VonwaonBitmap-16px**（16px 设计的像素点阵字体）+ TMP Font Asset Creator：

| 参数 | 值 | 为什么 |
|---|---|---|
| Sampling Point Size | **16** | 字体是 16px 设计的；设 10 会糊 |
| Padding | **1 px**（单位切 px） | 点阵字体不需要大边距 |
| Atlas Resolution | 2048（字符集小）/ 4096（全中文） | 16px 下 2048² 只装约 1.4 万字，`4E00-9FFF` 有 2.1 万 |
| Character Set | `0020-007F,3000-303F,4E00-9FFF,FF00-FFEF` | 中间两段是中文标点，缺了"："会变方块 |
| Render Mode | RASTER_HINTED | 点阵用位图模式 |
| 材质 Shader | **必须改成 `TextMeshPro/Bitmap`** | 配 Distance Field 会发虚 |

UI 字号用 16 的整数倍（16 / 32）。

之前的 `Ark Pixel 10px Mono zh-hans` 覆盖不足（像素中文点阵一般只到 GB2312 的 6763 字，而 `4E00-9FFF` 是 20992 个码位，TMP 遇到没有的码位**静默跳过**，所以看起来"字很少"）。诊断方法：右键 ttf → Create → TextMeshPro → Font Asset，把 Atlas Population Mode 改 Dynamic，输入缺的字，显示 □ 就是字体本身没有。

### 19.8 回血（HoT）：为什么不做成状态（✅ 已落地）

`Assets/Script/SkillSystem/Skill_Healing.cs`。按下 Q 之后的 `healDuration` 秒里，每帧回 `healAmount / healDuration` 点血，**期间可以正常跑跳攻击**。

**核心决定：不做 `Player_HealState`。**
状态机的语义是"独占" —— 进了 `HealState`，`Player_MoveState.Update()` 就不再跑，人就走不了路。而回血的设计意图恰恰是"边打边回"。所以它是**挂在玩家身上的一个计时器组件**，不是姿态。

这条分工其实早就写死在 `Skill_Base.cs` 第 9-11 行的注释里：

> dash 和 block 不走这个组件（就近连在 Player 状态机里）…这个基类是留给"有实际行为、需要单独挂一个组件"的技能用的，比如 `Skill_Healing`。

顺带的好处：**完全不用动 Animator**（没有新状态、没有新参数）。表现靠血条 + 可选特效，因为 `Entity_Health.Heal()`（第 108 行）内部会 `OnHealthChanged?.Invoke(...)`，血条自己就涨了，还自带 `isDead` 保护和 clamp 到 `maxHealth`。

**四个关键点：**

| 点 | 做法 | 为什么 |
|---|---|---|
| 入口 | `Player.Update()`，和 Tab 同层（不是 `PlayerState.Update()`） | 那里每个状态都跑 → 跑/跳/下落时都能按；放状态里会被"只能从 idle/move 起手"的条件卡住 |
| 共用 Q | 互斥写进 `Player_SkillManager.TryUnlock()`（扣点前 return false） | 光靠"设计上不能同时解锁"不成立 —— 点数够就能都买，两个 `WasPressedThisFrame` 抢同帧，格挡永远赢、回血变哑巴 |
| 冷却 | `SetSkillOnCooldown()` 在**按下瞬间**调到，从 `Skill_DataSO.cooldown` 读 | 回血期间连点不会无限续杯 |
| 死人不回 | `Update()` 里 `h.health == null || h.isDead` 就 `StopHealing()` | `Player_DeadState` 不调 `base.Update()`，但 `Player.Update()` 会跑，必须自己挡 |

**两个真踩到的坑：**

1. **`GetComponentInParent<Player>()` 一定失败**。`Skill_Healing` 挂在技能总管那个物体下（`Player_SkillManager.Awake` 里用 `GetComponentInChildren<Skill_Healing>()` 找它），它**不在 Player 层级里**，基类往上面找找不到。所以子类 `Awake()` 里补了 `if (player == null) player = FindAnyObjectByType<Player>();`，找不到就 `enabled = false` + `LogWarning`，别静默失效。
2. **`player.health` 不能在 `Awake()` 里缓存**。`Entity.health` 是在 `Entity.Awake()` 里才赋值的，Awake 阶段取可能是 null。所以用属性延迟取：`private Entity_Health Health => player != null ? player.health : null;`，订阅受伤放 `Start()`。

**Unity 里必须做的一件事**：把 `healing` 那个 `Skill_DataSO` 拖到 `Skill_Healing` 组件上的 `data` 槽。`data == null` 时基类 `IsUnlocked()` 会**直接放行**（方便调试），`Cooldown` 按 0 算 → 按 Q 就变成无限回血。

**规则都是 Inspector 字段**，可以在 Play 里边跑边试：`healAmount`（默认 30）、`healDuration`（默认 5）、`cancelOnDamage`（默认 false = 挨打不断，勾上 = 断）、`healVFX`（可选）。

### 19.9 已知限制

1. ~~healing 技能没实现~~ ✅ 已落地，见 19.8
2. `Skill_Dash.cs` / `Skill_Block.cs` 是废弃空壳（曾经的组件方案），可删
3. 解锁状态和技能点不存档，重开归零
4. `Player_SkillManager` 不在场景里时技能全部锁死（`CanUseDash` 第一步就 null 检查）—— 按 Shift 没反应先查这个
5. `perfectBlockWindow` / `blockDamageMultiplier` 还在 `Player` 上，不在 SO 里（要做干净的话得给 block 单独做 `Block_DataSO : Skill_DataSO`）


