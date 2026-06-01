# RigGS Unity Viewer - 修复与功能增强记录

## 修改日期
2026-06-01

## 修改摘要

修复了Unity RigGS Viewer项目的三个核心问题，并新增了模型旋转和骨骼拖拽交互功能：

1. **PLY加载失败** — ASCII格式PLY文件被BinaryReader读取，导致点云完全不可见
2. **缺少模型旋转** — 只能通过相机轨道查看，无法旋转模型本身
3. **缺少骨骼交互** — 骨骼只能播放动画，无法拖拽编辑

---

## 文件变更详情

### 1. `Assets/Scripts/PlyLoader.cs` — 重写

**问题**: 原代码使用 `BinaryReader` 读取PLY文件，但实际PLY文件为ASCII格式
(`format ascii 1.0`)。导致所有185,077个顶点加载失败，点云完全不可见。

**修复**:
- 新增格式自动检测：从header解析 `format` 字段
- 支持 `ascii` 格式：按行读取，空格分割解析 `x y z r g b`
- 保留 `binary_little_endian` 格式支持
- 使用 `CultureInfo.InvariantCulture` 确保跨平台数字解析一致性

### 2. `Assets/Shaders/PointCloudShader.shader` — 修复

**问题**: 原shader使用 `_ColorBuffer[instanceID]`，分批渲染时 `instanceID` 从0开始，第N批会错误读取颜色

**修复**:
- 新增 `_ColorOffset` 整数属性，shader中使用 `_ColorBuffer[_ColorOffset + instanceID]`
- 移除无效的 `UNITY_VERTEX_INPUT_INSTANCE_ID` 调用和 `multi_compile_instancing`

### 3. `Assets/Scripts/PointCloudRenderer.cs` — 修复+增强

**修复**: 每批渲染前设置 `pointMaterial.SetInt("_ColorOffset", start)` 确保颜色索引正确
**增强**: 新增 `modelRoot` 引用，点云位置通过 `rootMatrix.MultiplyPoint3x4()` 随模型旋转

### 4. `Assets/Scripts/RigGSController.cs` — 重写

**新增功能**:
- **左键拖拽旋转模型**: 在相机局部坐标空间中旋转 `modelRoot`
- **右键拖拽轨道相机**: 绕模型中心旋转
- **滚轮缩放**: 固定距离范围内的缩放
- **Tab键切换骨骼编辑模式**: 进入/退出关节拖拽模式
- **R键重置模型旋转**

**交互方案**:
| 操作 | 键位 |
|------|------|
| 旋转模型 | 左键拖拽 |
| 轨道相机 | 右键拖拽 |
| 缩放 | 滚轮 |
| 播放/暂停 | 空格 |
| 骨骼编辑 | Tab |
| 上一帧/下一帧 | 左右方向键 |
| 重置旋转 | R |
| 导出 | E |

### 5. `Assets/Scripts/JointDragHandler.cs` — 新建

**功能**:
- 鼠标射线检测关节碰撞体（使用 `jointLayerMask`）
- 拖拽时在垂直于相机方向的平面上移动关节
- 拖拽时高亮关节（黄色+放大1.5倍）
- 调用 `SkeletonVisualizer.SetJointPosition()` 实时更新骨骼姿态

### 6. `Assets/Scripts/SkeletonVisualizer.cs` — 增强

**新增公共API**:
- `GetJointObjects()` — 返回关节GameObject列表
- `SetJointPosition(int, Vector3)` — 设置单个关节位置并触发骨骼更新
- `MarkJointEdited(int)` — 标记关节为手动编辑

**其他改进**: 关节碰撞器半径增大到2.5，零长度骨骼保护

### 7. `Assets/Scripts/RigGSViewerSetup.cs` — 新建

运行时/编辑器自动配置场景：Camera、EventSystem、Controller、PointCloud、Skeleton、JointDragHandler

### 8. `Packages/manifest.json` — 修复

添加缺失的Newtonsoft.Json依赖: `"com.unity.nuget.newtonsoft-json": "3.2.1"`

---

## 项目文件结构
```
Assets/
├── Data/
│   ├── ply_frames/          # 50帧PLY点云数据 (ASCII格式)
│   │   ├── frame_0000.ply
│   │   └── ... (frame_0049.ply)
│   └── animation.json       # 骨骼动画数据
├── Scripts/
│   ├── PlyLoader.cs         # PLY加载器 (ASCII+Binary)
│   ├── PointCloudRenderer.cs # GPU实例化点云渲染
│   ├── RigGSController.cs   # 主控制器
│   ├── RigGSViewerSetup.cs  # 场景自动配置
│   ├── SkeletonVisualizer.cs # 骨骼可视化+编辑
│   └── JointDragHandler.cs  # 关节拖拽交互
├── Shaders/
│   └── PointCloudShader.shader
└── Scenes/
    └── RigGSViewer.unity
```

## 技术要点

- **点云渲染**: `Graphics.DrawMeshInstanced` + `ComputeBuffer` GPU实例化
- **分批渲染**: 每批最多1023个实例，通过 `_ColorOffset` 正确索引颜色
- **关节拖拽**: 基于 `Plane.Raycast` 在相机前方平面上3D拖拽
- **PLY数据**: 185,077个高斯点 × 50帧，每帧约7MB