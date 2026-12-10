# 客家文物档案（新增，2026-12-08）

为了补齐 CS423 Deliverable 1 的：

> Selecting an object (adding it to inventory or shopping basket)

主场景里增加了 3 件可收录的“土楼文物展品”和“客家文物档案”HUD。

## 1. 玩法

- 主场景：`Assets/Scenes/Tulou_PCVR.unity`
- 出生点前方有 3 件展品：
  - 茶盏（厨房生活）
  - 谷穗（粮仓生产）
  - 夯土样本（建造材料）
- 桌面：
  - 点击画面锁定鼠标；
  - 准星对准展品，左键收录；
  - `Esc` 释放鼠标。
- VR：
  - 手柄射线对准展品；
  - Trigger 收录。

收录后：

- **展品仍然留在展台上**，不会被拿走；
- 展品出现金色边框/底座圈；
- 标签从 `可收录` 变成 `✓ 已收录`；
- 左上角“客家文物档案”从 `0/3` 更新到 `3/3`；
- 中上方弹出更明显的“已收录：茶盏”提示；
- 再次选择同一件，提示“已经收录”，不会重复添加。

## 2. 查看档案

- 点击左上角已经点亮的档案格；
- 弹出该展品的名称 + 简介；
- 点击“关闭”收起；
- 未收录的格子点击时提示“先收录这件展品”。

## 3. 脚本

```text
Assets/TulouProject/Scripts/CollectibleItem.cs
Assets/TulouProject/Scripts/CollectibleInventory.cs
Assets/TulouProject/Scripts/CollectibleLabel.cs
Assets/TulouProject/Scripts/VRCollectibleInteractable.cs
Assets/TulouProject/Scripts/DesktopRayPointer.cs   （扩展 CollectibleItem 射线）
```

场景生成工具：

```text
Assets/TulouProject/Editor/InventorySetup.cs
菜单：Tulou ▸ 场景 ▸ 添加物件采集与库存
```

重复执行会先删掉旧的 `CollectibleSetup` / `InventoryHUD`，再重新生成。

## 4. 启动防误触

- 场景加载/XR 初始化阶段有 1.5 秒的收录保护；
- 锁定鼠标的第一下只用于“点击画面/窗口焦点”，不会直接收录；
- 同帧只结算一件；
- 0.25 秒内只结算一件。

## 5. 验证

- Unity 2022.3.62f3c1 编译通过；
- Windows x64 构建成功；
- 启动 HUD 为 `客家文物档案 0/3`；
- 展品选中后保留在展台，并出现金色标记；
- 档案格可点击查看简介。

## 6. 对应评分

```text
Functionality — Selecting objects：10 marks
Extra feature：文物档案清单 + 展品简介
```

## 7. 已知限制

- HUD 是 Screen Space Overlay；VR 里是头显固定 HUD，尚未在真机确认舒适度；
- 展品是简单几何体，重点是“选择—收录—查看档案”的闭环；
- VR 仍需在课程头显上实际测试 Trigger 收录。
