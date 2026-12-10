环境音来源（2026-12-03 更新）
================================

本目录已从程序生成的占位环境音，替换为真实现场录音：

- `Tulou_Courtyard_Ambient.wav`
  - 来源：OpenGameArt “Park ambiences” / Thimras
  - 原始录音：`park_ambience_birds.wav`
  - 许可：CC0 1.0
  - 处理：截取 30 s、首尾淡入淡出，保留鸟鸣/公园风声。

- `Tulou_Hall_Ambient.wav`
  - 同一真实录音的另一个片段；
  - 处理：30 s、1.8 kHz 低通、降低高频、首尾淡入淡出；
  - 用作祖堂较安静的室内/半室内环境声。

原作者：Thimras  
页面：https://opengameart.org/content/park-ambiences  
许可：CC0 1.0（可商用、可修改、无需署名）

替换方法：
1. 用同名 WAV 覆盖本目录文件；
2. 或在 Unity 中选中 `Audio_Courtyard` / `Audio_AncestralHall`
   的 AudioSource，把 Clip 换成你的音频；
3. 保持 AudioSource 的 Loop = true、Play On Awake = false、
   Spatial Blend = 0。

说明：这是现场公园录音，不是土楼实地录音；如果后续能拿到土楼现场
录音，直接替换同名文件即可。
