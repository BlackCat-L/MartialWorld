# MartialWorld（武林世界）

Unity / 团结引擎工程：武侠动作向原型与研究导入管线。

> **研究导入产物仅供私人学习对照，勿二次分发原作美术。**  
> 可发行内容请走白盒 / 自制 / 商城授权资源。

## 环境

| 项 | 说明 |
|----|------|
| 引擎 | 团结（Tuanjie）1.11.2（Unity `2022.3.62t19`） |
| 渲染 | URP |
| 平台 | Windows 编辑器优先 |

克隆后用对应编辑器打开本目录即可。`Library/` 会本地生成，不必提交。

## 仓库里有什么

```
Assets/_Game/          玩法、白盒、研究导入工具脚本
Assets/_Research/      研究导入输出（场景 / Mesh / 材质 / 角色）
Assets/Plugins/        第三方插件（DOTween、GladeKit 等）
Packages/              UPM 依赖
ProjectSettings/       工程设置
doc/                   制作过程与研究笔记
```

**未纳入 Git（见 `.gitignore`）：**

- `Library/`、`Temp/`、`Logs/`、`UserSettings/`
- `Assets/Art/`：原作素材体量大且不宜公开分发；本机可放在 `Assets/Art/流星素材/` 或 `F:\流星蝴蝶剑\流星素材`，导入器会按候选路径查找

## 两条路径（勿混用）

| 路径 | 目的 | 资源 |
|------|------|------|
| **产品** | 可玩内容迭代 | 白盒 / 自制 / 授权资源 |
| **研究** | 对照原作格式与手感 | 本地研究素材 → `Assets/_Research/` |

编辑器菜单：**武林世界** → 研究导入 / 白盒 / 工程  
（代码命名空间仍为 `EdgeGap.*`，与菜单显示无关。）

## 快速试玩（Sn04）

1. 打开场景：`Assets/_Research/Sn04/Sn04_Playable.scene`
2. 进入 Play：
   - **WASD** 移动  
   - **右键** 锁定视角，**Esc** 解锁  
   - **左键** 攻击  
3. 若场景缺失，先在菜单执行研究导入，再生成可玩场景：  
   **武林世界 → 研究导入 → 生成 Sn04 可玩场景（p0 战斗）**

角色与场景导入 Scale 不一致时，可玩场景会按 `场景Scale/角色Scale` 对齐人景比例，并启用原作 `Volumes_Hidden` 碰撞盒。

## 文档

完整说明见 **[doc/README.md](doc/README.md)**。

推荐顺序：

1. [项目边界与路径](doc/00-概览/项目边界与路径.md)
2. [正常产能 vs 格式转换](doc/01-制作过程/正常产能vs格式转换.md)
3. [制作时间线](doc/01-制作过程/制作时间线.md)
4. [角色管线](doc/02-研究导入/角色-管线.md) → [场景 GMDL](doc/02-研究导入/场景-GMDL.md)

## 克隆与推送

```bash
git clone git@github.com:BlackCat-L/MartialWorld.git
cd MartialWorld
```

远程：

- HTTPS：`https://github.com/BlackCat-L/MartialWorld.git`
- SSH：`git@github.com:BlackCat-L/MartialWorld.git`

## 许可与边界

- 本仓库代码与文档按项目约定使用。
- `_Research` 与任何原作衍生美术：**仅私人学习，禁止二次分发 / 上架。**
