# 场景导入：GMDL（`.gmb`）

## 用途

把原作关卡网格（如 `sn01.gmb`）导入为 Unity Mesh + 材质，输出研究场景 `Sn01_Research`。

## 入口

- 菜单：`武林世界 / 研究导入 / 打开场景一键导入窗口`（可选 sn01–sn22）  
- 快捷：`武林世界 / 研究导入 / 导入场景 Sn01|Sn02（私人学习）`  
- 代码：`EdgeGapSceneResearchImporter`、`EdgeGapSceneImportWindow`、`GmdlReader`  
- 输出：`Assets/_Research/SnXX/`

## 格式要点（已验证）

- 魔数：`GMDL V1.00`  
- 布局概要：贴图表 → shader 表 → `nObj, pad, totV, totF` → 物体  
- **shader 贴图索引**：`nsh` 可比 `ntex` 多 1～N；**除最后一个 shader 外**，每个 shader 后跟 `int32` 贴图下标（可为 `-1`）。旧逻辑只处理 `nsh==ntex+1`，会在 sn02 等关卡读崩。  
- 顶点 36B：`pos3 + nrm3 + rgba + uv2`  
- 三角面 28B：`shaderIdx + i0 + i1 + i2 + nrm3`  
- 坐标：多为 **Z-up 世界坐标** → Unity Y-up（`ToUnity`），默认 scale `0.01`  
- 贴图：按 shader/贴表索引加载；曾踩过 **索引从 1 起** 导致大面积灰模的问题；`.ifl` 会回退到同名静帧图
## 和角色管线的差别

| | 场景 GMDL | 角色 SKC |
|--|-----------|----------|
| 变形 | 静态 Mesh | 蒙皮 SkinnedMesh |
| 动画 | 无（或另接） | AMB + Pos |
| Scale | ~0.01 | ~0.05 |
| 坐标 | YZ 交换为主 | YZ 交换 + quat 重映射 |

## 相关文档

- [格式速查](格式速查.md)  
- [制作时间线](../01-制作过程/制作时间线.md)
