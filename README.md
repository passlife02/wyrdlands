# WYRDLANDS · 荒境

第一人称写实荒野探索原型。Unity 2022.3.62f3c1 · Built-in Render Pipeline · Windows x64。

六片互为邻居的野境共享一张连续大陆：从雨声谷的冷杉苔地出发，穿过金色松林、黑水沼泽、霜脊雪峰、风蚀高地，最后走到仍在喷发的余烬山原。目标是做出《Green Hell》式的潮湿丛林压迫感与《英灵神殿》式的开阔、荒凉、可跋涉的北境气质——而不是把地形涂成六块颜色。

![WYRDLANDS 六域实机画面](Showcase/six-reaches.jpg)

## 直接运行

双击 **`Build/Wyrdlands/Wyrdlands.exe`**（Windows x64，整份 Build 目录约 432 MB，需一起保留）。

| 按键 | 行为 |
| --- | --- |
| `W A S D` | 行走，真实贴合起伏地表与浅水 |
| `Shift` | 奔跑 |
| `Space` | 跳跃 |
| `Mouse` | 第一人称视角 |
| `T` | 时间快进 3 小时 |
| `R` | 切换天气 |
| `G` | 暂停 / 继续昼夜流转 |
| `K` | 手动切换季节：春 → 夏 → 秋 → 冬（闲逛时也会缓慢换季） |
| `Esc` | 释放或重新锁定鼠标 |

进入新区域时左下角会淡入中文区域名、英文地名与一句现场手记；右上角显示当前时刻和天气。

## 当前版本实机画面

### 六个区域 · 同一个连续世界

| 雨声谷 · 温带湿林 | 琥珀松林 · 金色松坡 | 黑水沼泽 · 阴湿泥炭地 |
| --- | --- | --- |
| ![](Showcase/00_verdant_woodland.png) | ![](Showcase/01_aurelian_goldwood.png) | ![](Showcase/02_gloamfen_mire.png) |
| **霜脊群山 · 雪盖冰碛湖** | **风蚀高地 · 干草与砂砾丘** | **余烬山原 · 焦土与活火山** |
| ![](Showcase/03_frostfang_peaks.png) | ![](Showcase/04_sunscar_prairie.png) | ![](Showcase/05_cindersoul_barrens.png) |

### 天气不是一层雾

![六种天气](Showcase/weather-six-states.jpg)

上排：雨声谷大雨 → 琥珀林晨雾 → 黑水沼泽毒雾。下排：霜脊降雪 → 风蚀高地沙尘暴 → 余烬山原火山灰喷发。

- **雨 / 雷暴**：雨丝、水面扰动、灰蓝雨雾；雷暴时云层、天空与环境光被闪电照亮。
- **晨雾 / 毒雾**：真实深度雾，毒雾带黄绿色散射，远处松影按距离衰减。
- **降雪 / 沙尘暴**：近景雪粒、黄色尘霾与受染天空；沙尘天大幅压暗直射光。
- **火山灰**：天空与全局光转为暗红，灰烬飘落；余烬山原在晴天也存在持续喷发柱、橙色火星和夜间熔岩辉光，火山灰天气触发更强爆发。

### 昼夜

![昼夜与雷暴](Showcase/day-night-weather.jpg)

清晨冷雾、正午高对比、黄昏暖边、蓝调月夜。夜间已重新调过月光与环境底光：不是把画面直接压成全黑，而是保留深蓝天空、远山轮廓、林下草丛与水面高光的可辨认度。`T` 可快速跨时段查看光照连续变化。

## 世界是怎么做出来的

| 层 | 做法 |
| --- | --- |
| **连续大陆** | 2049×2049 世界高度场，大陆轮廓 + 山脊噪声 + 水力/热侵蚀；不是平面拼图。海、岸、湖、雪线、熔岩口均由同一高度数据驱动。 |
| **六域气候** | 每个区域有温度、湿度、降雨、植被、光照、雾色与天空参数；生物群系权重平滑过渡，岸线岩石带、林缘草地与高山雪线自然咬合。 |
| **真实植被** | 从原始 Unity 资产包筛选并适配：高针叶松、枯立木、雪松、蕨类、芦草、干草、苔草等；按海拔、坡度、湿度与区域密度真实实例化。 |
| **地表材质** | `Wyrd/Terrain Real` 以资产包真实苔土扫描 `Ground_D` 的三个世界尺度叠加，按六域分别染成湿苔、琥珀针叶土、黑泥炭、霜灰、风蚀黄土与火山灰；配合 `Ground_N` 法线与实拍雪盖。 |
| **天空与季节** | `WyrdAtmosphereDome` 自研穹顶：多层云、太阳盘、散射、晨昏暖边、闪电染色、昼夜插值；云层随天气与季节改变风向、速度和云型，还加入了晴朗夜空的星点、月盘与冬季极光着色。 |
| **水体** | `WyrdWater` 多层解析波面、Fresnel、天空渐变反射、细碎太阳高光、距离雾，以及随浅水风浪漂移的浮萍 / 藻膜色块；黑水泥潭会压低反射并显露湿地植被。 |
| **熔岩与火山** | 余烬山原真实火山锥、熔岩湖 / 熔岩溪与橙红点光；`WyrdWeather` 粒子系统在喷发前持续向上升烟囱注入烟尘和火星。 |
| **第一人称** | 重力、加速度、奔跑、跳跃、鼠标视角、贴地高度采样；涉水与深水阻挡，而不是悬浮贴图。 |
| **HUD** | 运行时 IMGUI 自绘：顶部刊头、右上时刻/天气、左下地区手记、底部按键提示；全部支持 16:9 与 1600×900 实机截图。 |

## 已修复的重点问题

这一轮不是只换颜色，而是沿着“看起来像真实荒野”逐项排查：

- 修正了材质球 / 着色器不兼容导致的洋红表面、旧平涂地形覆盖真实资产的问题。
- 修正了天空盒把实体云穹顶挡住、云颜色过曝与日出日落光照方向不匹配的问题。
- 修正植被比例失真：异常灌木不再变成挡住镜头的巨物，松树、枯木、草与地表高度分层更自然。
- 重新雕过山脊与火山锥：雪峰有突出的锯齿岩壁，余烬山原从缓丘抬升到真正能读出火山口与熔岩的锥体。
- 修复火山烟柱过小过稀：烟尘寿命、尺寸、噪声、喷发速率和预热时间一起调整；现在余烬山原晴天可见持续烟柱，火山灰天气可见更浓的黑烟和橙红火星。
- 夜间原先几乎全黑；提高月光方向光、天空环境底光与蓝调地平线后，夜景仍暗但能看清近景与远山。
- 修复植被实例管理、区块刷新与巡检相机落点；最终 build 0 errors，`-wyrdExploreShot` 自动巡游 17 张实机截图全部成功退出。

## 2026-12-29 写实材质迭代

这轮专门处理“旧版地表像统一抹了一层绿黄颜料、水面是规整镜面”的问题：

- **地表真的有了纹理**：`WyrdTerrainReal.shader` 改用 `Ground_D.tga` 三个不同旋转尺度的扫描混合，再按六域染成苔湿土、琥珀针叶土、黑泥炭、霜地、风蚀黄土和火山灰；不再用单色或纯程序色块。`Snow Cover_BC.tga` 负责真实雪盖，`Ground_N.tga` 提供地表起伏法线。
- **湿度与积雪分层**：雨林与沼泽的湿润区域压暗并降低光泽，霜脊的高海拔与生物群系权重混合积雪白；火山和草原保持干燥哑光。材质还保留了熔岩缝的发光通道。
- **水面重做调色**：去掉产生大面积黑白条纹的折射 / 泡沫试验，回到稳定的多频解析波浪。压低海面镜面占比、把浮萍改成风驱动的碎斑岛屿，黑水沼泽现在是深墨绿色水面加浅绿藻膜，远景仍有风纹和距离雾。
- **云随风走**：天空穹顶云层漂移现在真正由 `WyrdWeather` 的风向与风速驱动，并随天气（雷暴、沙尘、降雪等）和季节改变；春、夏、秋、冬的云量、云型和光色各有差异。
- **夜空与季节**：大气着色器加入星点闪烁、月盘与冷色光晕、冬季极光帘幕；`K` 手切四季，闲逛状态下约 95 秒缓慢换季，日照高度与环境颜色随季变化。
- **最终验证**：`Logs/build_v8.log` 显示 `Build Finished, Result: Success`；`Build/Wyrdlands/Wyrdlands.exe -wyrdExploreShot` 退出码 0，`TOUR_OK shots=17`，本次 17 张 1600×900 实机图已替换进 `Showcase/` 并重新合成拼图。

## 自动巡检与验证

最终构建与运行结果保存在项目内：

```powershell
# 构建（Unity 2022.3.62f3c1）
Unity.exe -batchmode -quit -projectPath "<项目目录>" -executeMethod WyrdBuild.BuildWindows -logFile Logs/final_build.log

# 无人值守巡检：六域实景 + 六种天气 + 晨/午/昏/夜 + 雷暴，共 17 张 1600×900 PNG
Build\Wyrdlands\Wyrdlands.exe -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -logFile run.log -wyrdExploreShot ShowcaseTmp
```

本次最终验证记录：

- `Logs/build_v8.log`：`Build Finished, Result: Success.`，最新 Windows Player 构建成功。
- `Wyrdlands.exe` 退出码 `0`，完成 17 张全分辨率截图；日志 `WYRDLANDS LIVING WORLD TOUR_OK shots=17`。
- 运行日志含 `WYRD_PLUME plumeN=... sparks=...`，确认火山喷发粒子持续存活并向上升。
- 最新完整截图集：`Showcase/00_...png` 至 `Showcase/16_thunderstrike.png`；天气组在 `Showcase/Weather/`；巡检坐标、时刻、实例数与可见区块数在 `Showcase/tour.log`。

## 目录

| 路径 | 内容 |
| --- | --- |
| `Build/Wyrdlands/` | 可直接运行的 Windows x64 Player |
| `Assets/Scripts/WyrdWeather.cs` | 昼夜、天气、雾、雨雪/沙尘/火山粒子、 Lightning、大气配色 |
| `Assets/Scripts/WyrdAtlas.cs` | 六域名称、手记、天色/环境光/昼夜参数 |
| `Assets/Scripts/WyrdVoyager.cs` | 第一人称移动与 IMGUI HUD、自动巡检相机 |
| `Assets/Scripts/WyrdRuntimeWorld.cs` | 世界区块、材质与植被模板、实例化、实时重建 |
| `Assets/Scripts/WyrdWorldGenV2.cs` / `WyrdSculpt.cs` | 大陆高度场、侵蚀、区域塑形与火山口/山脊雕刻 |
| `Assets/Editor/` | 资产绑定、世界烘焙、Windows Player 构建与验证入口 |
| `Assets/Shaders/` | 真实地形、实体大气穹顶、动态水、熔岩等着色器 |
| `Showcase/` | 最新实机截图、拼图与最终巡检日志 |
| `Packages/` / `ProjectSettings/` | Unity 工程依赖与设置 |

## 2026-12-30 写实林地、草 LOD 与性能

本轮把画面从“灰、秃、漂”推进到较完整的湿润林地，同时也保留了未收尾的问题：

- **地表**：扫描土纹 + 苔藓按高度混合，四象限无平铺；湿腐殖土偏暖褐，苔藓偏深绿。每像素噪声由约 48 次 hash 降到温带约 16 次，雪地约 20 次。
- **草**：自研根植于地表的宽叶草丛，10 米内 14 片叶 hero 网格，10–27 米降为 4 片叶；前向视锥与距离剔除，GPU 实例化。草仍不是 alpha-card 模型，也不是 Indirect/Hi-Z。
- **水**：调研并试接了 NVJOB Water Shaders V2（MIT）的 Surface 与 Specular 两版；在 Gamma + Built-in 低配路径下水色发白，未作为主水体启用，源码与许可保留在 `Assets/ThirdParty/NVJOBWater`。最终主水仍为自研深青反射水。
- **地形**：加入离线热力侵蚀松弛（参考 UnityTerrainErosionGPU 的崩积坡角思路），重新烘焙；不是原仓库的 GPU compute 版本，也没有实现河流侵蚀。
- **雪地**：降低雪面 albedo 增益，避免亮部死白，保留坡面棱线与纹理。

同机 1600×900、雨声谷 8 秒无锁帧基线：

| 配置 / 版本 | 平均 FPS | 平均帧时 | P95 | 最差帧 |
| --- | ---: | ---: | ---: | ---: |
| 仅关闭草（定位成本） | 68.7 | 14.55 ms | 15.51 ms | 59.78 ms |
| 关闭海面（定位成本） | 59.2 | 16.89 ms | 23.95 ms | 31.60 ms |
| **当前完整场景** | **59.7** | **16.76 ms** | **24.13 ms** | **29.12 ms** |

平均帧率已到约 60 FPS，但 P95 仍有偶发卡顿；海面反射与草的填充开销是后续重点。[最新基准日志](Showcase/perf_latest.log)

复测：

```powershell
Build\Wyrdlands\Wyrdlands.exe -wyrdBench -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile Logs\bench_latest.log
```

自动化巡游：

```powershell
Build\Wyrdlands\Wyrdlands.exe -wyrdExploreShot C:\Temp\wyrd-caps -screen-fullscreen 0 -screen-width 1600 -screen-height 900
```

## 说明

这是可玩的第一人称探索原型，不是已完成的商业游戏：目前世界生成、探索、天气和时间变化可运行；采集、建造、战斗、存档等玩法系统尚未接入。视觉上仍以真实资产包 + 自研程序化世界为基础继续迭代，不把低多边形或平涂色块当最终美术。
