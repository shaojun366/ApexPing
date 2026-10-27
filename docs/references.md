# ApexPing 视觉与行为依据

核对日期：2026-10-26。

## 官方参考

- [Apex Legends: Arsenal Patch Notes — Ping System Updates](https://www.ea.com/technology/news/arsenal-patch-notes)
- [同一公告的 EA 官方论坛版本](https://forums.ea.com/blog/apex-legends-game-info-hub-en/apex-legends%E2%84%A2-arsenal-patch-notes/9466273)
- [EA 官方轮盘图片](https://media.contentapi.ea.com/content/dam/apex-legends/common/articles/arsenal-patch-notes/apex-legends-arsenal-patch-notes-asset-05.png.adapt.1920w.png)

该公告确认默认轮盘加入 Avoid Area、Enemy Audio 和 Regroup。图片标出了完整八向位置。实现以该图作为可核验的基准，而非未经核实地声称与 2026 年当前客户端每一处细节一致。

## 视觉对应

| 信号 | 参考造型 | 本项目实现 |
| --- | --- | --- |
| Avoid | 橙黄色实心叉号 | 对角实心叉号 |
| Enemy Audio | 红色竖条声波 | 红色对称音频柱 |
| Looting | 橙黄色伸手取物与箱体 | 从右上伸入、手指朝下的手及分成两面的箱体 |
| Attack | 红色三向进攻箭头 | 连贯的三叉箭头，中心向下收成细长尖尾 |
| Regroup | 橙黄色双弯曲分支汇合箭头与地面圆环 | 左右弯曲分支汇成向下箭头，下方为扁椭圆地面环 |
| Defend | 橙黄色盾牌与地面圆环 | 双层盾牌和地面圆环 |
| Watching | 橙黄色眼睛及上下三角 | 眼形镂空，上三角朝上、下三角朝下 |
| Enemy Activity | 红色活动人物 | 带水平扫描切条的奔跑人物剪影 |

轮盘采用细圆环、大中心区、半透明环带和细径向分隔线；避免早期原型的独立彩色卡片式扇区。0.8.1 移除各扇区文字，选中名称仍在中央显示。屏幕信号使用图标、细引线和地面小环，移除文字牌。

这些图标由代码重绘，有细节差异，不是游戏提取素材。中文文案是本项目对官方英文标签的翻译，不保证与特定地区客户端的翻译完全相同。默认提示音为合成 WAV。

## 桌面适配

- 轮盘在鼠标按下位置呼出，不锁定鼠标，也不把鼠标强制移回屏幕中心。
- 单击标记位置，双击标记敌人；没有游戏场景和物体识别能力。
- 没有物品请求、倒地轮盘、跳伞轮盘、地图上下文信号或多人同步。
- 支持本机信号、中文角色语音、图片表情和徽章投掷。

## 徽章素材（2026-10-20）

从本机 Apex Legends 的 `common.rpak` / `common(01).rpak` 读取 S29 全息喷漆材质，通过 RSX 2.4.0 定向导出颜色贴图，原样保留 PNG 像素和透明通道。素材来自以下材质：

- `hspray_epic_v25_rankedplayer_s29_rookie_01_sknp`，颜色贴图 GUID `1D277C6726BE070D`
- `hspray_epic_v25_rankedplayer_s29_master_01_sknp`，颜色贴图 GUID `0299A944F7A578B6`
- `hspray_epic_v25_rankedplayer_s29_predator_01_sknp`，颜色贴图 GUID `A7F68B93139F28F9`

本地 `badge-assets/manifest.json` 记录导出图像 SHA-256；构建后位于 `badges/manifest.json`。这些本机游戏素材不提交到源码，也不属于项目 MIT 代码许可证。F2 轻按 / 长按轮盘和桌面投影动画是本项目的适配实现，不宣称是游戏原生动画或影响游戏内装备。


## 小水怪素材

小水怪采用本机游戏 `mdl/props/nessie/nessie.rmdl`（GUID `6660c7accdde273e`），通过 RSX 2.4.0 导出 LOD0 CAST。模型包含 1,131 个顶点、1,856 个三角形，转换为轻量 NPET v1 二进制网格，保留位置、法线、UV 和用于头颈 / 脚蹼运动的骨骼权重。

颜色贴图为 `charm_apex_theme_v20_meltdown_nessie_plush01_mn_col.png`，原样复制，未重绘或修改。模型归一化为 Y 轴向上、脚底为零的坐标；桌面程序使用 WPF 3D 渲染和程序动画，不声称这些待机 / 走动动作是原生游戏动画。来源和输出校验值见本地 `pet-assets/nessie/manifest.json`，构建后为 `pets/nessie/manifest.json`。

游戏文件只读，模型与贴图不提交到源码，也不属于项目 MIT 代码许可证。素材缺失时，程序采用自带的简化矢量小水怪。
