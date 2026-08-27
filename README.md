# 3D ARPG 动作角色扮演游戏

基于 **Unity 3D + Invector 第三人称控制器** 开发的一款开放世界动作角色扮演游戏。包含完整的账号存档、角色创建、第三人称战斗、锁敌、武器切换、背包快捷栏、商店经济、NPC 对话任务、敌人重生等核心系统。

![Unity](https://img.shields.io/badge/Unity-600000.svg?style=flat&logo=unity&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?style=flat&logo=c-sharp&logoColor=white)

---

## 🎮 功能特性

### 账号与存档系统
- 用户注册 / 登录，密码校验、重复注册检测
- **按账号分文件持久化存储**（`save_{userID}.json`），单例 + DontDestroyOnLoad 跨场景传递用户数据
- 每账号支持 **最多 5 个存档位**，可读取 / 新建 / 删除，删除前二次确认弹窗
- 旧版全局存档自动迁移至首个老账号

### 角色创建系统
- 多角色左右切换预览、角色命名
- 角色 ID 与存档绑定，进入游戏后按选择动态实例化对应角色预制体

### 战斗系统（Invector 集成）
- 鼠标左键：普通攻击
- **数字 1：重击技能**
  - 有武器：伤害 ×2，蓝色刀光拖尾特效
  - 空手：伤害 ×1.3，无拖尾
  - 3 秒冷却，UI 显示冷却遮罩 + 倒计时
- **鼠标中键：锁敌**，相机自动跟随目标、头顶锁定标记，敌人死亡自动解除锁定，死亡目标不可再次锁定

### 武器切换系统
- 按住 **G 键** 呼出武器转轮菜单（呼出时游戏暂停）
- 鼠标移动悬停选择武器 / 空手，松开确认装备
- 空手图标使用 gloves 贴图

### 背包与快捷栏
- ScriptableObject 定义道具数据（名称 / 图标 / 描述 / 堆叠上限）
- 碰撞拾取、自动堆叠、格子 UI 实时刷新
- **鼠标滚轮**切换快捷栏，**E 键**使用选中道具
- 快捷栏仅放置消耗品，武器通过转轮切换，两者分离管理

### 商店与经济系统
- NPC 碰撞触发商店 UI，商品购买扣除金币，自动加入背包
- ESC 关闭商店时**立即重置角色输入**（修复滑行 Bug）
- 击杀敌人掉落**世界空间金币**（物理弹跳 + 靠近自动拾取）
- 金币数量 UI 数字滚动动画反馈

### 任务与对话系统
- 接入 DDSystem 对话插件，打字机文字效果、多角色对话
- 对话结束回调驱动任务推进与物品奖励发放
- 任务状态机 + 击杀计数 + 目标文本实时刷新

### 敌人 AI 与重生
- 基于 Invector AI 实现敌人行为（近战攻击、追击）
- 死亡后 **20 秒**尸体消失、**30 秒**在初始生成点重生，支持反复刷怪
- 伤害飘字采用**对象池**管理，渐显 → 上升 → 淡出生命周期动画

### UI 与反馈
- HUD：血条、体力条、金币显示（滚动动画）
- 伤害飘字（对象池 + 随机偏移，避免重叠）
- 小地图（右上角 Panel_Map，相机跟随玩家）
- 重击技能冷却 UI（遮罩 + 倒计时）

---

## 🛠 技术栈

| 模块 | 技术 |
|------|------|
| 引擎 | Unity 3D |
| 第三人称控制器 | Invector 3rd Person Controller（Melee Combat） |
| 对话系统 | DDSystem |
| UI | UGUI / TextMesh Pro |
| 数据持久化 | JsonUtility + persistentDataPath |
| 特效 | Particle System / Trail Renderer |
| 音频 | AudioSource + Coins.wav 等 |

---

## 📁 项目结构

```
Assets/
├── Scenes/                    # 场景
│   ├── login.unity            # 登录注册界面
│   ├── creater.unity          # 角色创建界面
│   └── Main 1.unity           # 主游戏场景
├── Scripts/                   # 游戏逻辑脚本
│   ├── LogIn.cs               # 登录逻辑
│   ├── Register.cs            # 注册逻辑
│   ├── SaveSelectPanel.cs     # 存档选择面板
│   ├── charaterCreation.cs    # 角色创建
│   ├── ShopOpen.cs            # 商店触发与关闭
│   ├── ShopItam.cs            # 商品购买
│   ├── WeaponWheelUI.cs       # G键武器转轮
│   ├── HeavyAttackSkill.cs    # 重击技能（冷却/拖尾/伤害）
│   ├── DamagePopUp*.cs        # 伤害飘字（对象池）
│   ├── CoinPickup.cs          # 金币拾取
│   ├── CoinDisplay.cs         # 金币显示UI
│   ├── MinimapController.cs   # 小地图
│   ├── EnemyRespawn.cs        # 敌人重生
│   └── ...
├── 背包系统/New Folder/        # 背包与快捷栏系统
│   ├── GameTask.cs            # 任务调度/敌人监听
│   └── InventorySystem.cs     # 快捷栏绑定与UI
├── 素材/Scripts/Controller/    # 角色控制
│   └── LockOnSystem.cs        # 锁敌系统
├── Invector-3rdPersonController/  # Invector 插件（勿改源码）
├── DDSystem/                  # 对话插件
└── Prefabs/                   # 预制体（金币、特效等）
```

---

## 🎯 操作指南

| 按键 | 功能 |
|------|------|
| WASD | 移动 |
| Shift | 跑步 |
| 空格 | 跳跃 |
| 鼠标左键 | 普通攻击 |
| 数字 1 | 重击技能 |
| 鼠标中键 | 锁敌 / 取消锁敌 |
| G（按住） | 呼出武器转轮 |
| 鼠标滚轮 | 切换快捷栏 |
| E | 使用选中道具 |
| ESC | 关闭商店 / 菜单 |

---

## 🚀 运行说明

1. 使用 **Unity 2021.3+（内置渲染管线 Built-in）** 打开项目
2. 打开场景 `Assets/Scenes/login.unity`
3. 点击 Play 开始游戏
4. 注册账号 → 登录 → 新建/读取存档 → 角色创建 → 进入主场景

> ⚠️ 注意：项目使用 Invector 与 DDSystem 商业插件，如遇授权问题请自行处理相关资源。

---

## 📝 开发日志

- [x] 登录注册 + 按账号分档存储
- [x] 角色创建
- [x] Invector 战斗集成（普通 / 重击 / 锁敌）
- [x] G 键武器转轮
- [x] 背包快捷栏（滚轮 + E）
- [x] 商店经济 + 金币掉落特效
- [x] NPC 对话任务
- [x] 敌人死亡重生
- [x] 伤害飘字（对象池）
- [x] 重击技能强化（拖尾 / 冷却 UI / 伤害区分）

## 🗓 待办

- [ ] 更多技能（旋风斩 / 冲刺斩 / 格挡反击）
- [ ] 任务线扩展
- [ ] Boss 战设计
- [ ] 地图场景扩展
- [ ] 手柄支持

---

## 📄 开源说明

本项目为个人学习与作品集项目，使用到 Invector、DDSystem 等第三方插件，请遵守各插件的授权协议。个人原创代码遵循 MIT License。

---

**开发者**：[liyujuan030823](https://github.com/liyujuan030823)
