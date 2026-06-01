# RigGS Visualize 
This projecy is based on [RigGS CVPR2025](https://github.com/yaoyx689/RigGS#) and is a final work for XMU Computer Vision course 2025-2026.

We aim to reproduce this project and visualize the results of RigGS by unity3D.  

## 使用方法
在MainCamera挂载的代码下填入RigGS跑出的动画帧数据，包括ply_frames和animation.json文件。若为空，则使用项目中".\Assets\Data\"的路径

## 交互方案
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


## 技术要点

- **点云渲染**: `Graphics.DrawMeshInstanced` + `ComputeBuffer` GPU实例化
- **分批渲染**: 每批最多1023个实例，通过 `_ColorOffset` 正确索引颜色
- **关节拖拽**: 基于 `Plane.Raycast` 在相机前方平面上3D拖拽
- **PLY数据**: 185,077个高斯点 × 50帧，每帧约7MB