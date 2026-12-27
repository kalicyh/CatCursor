# 喵趣光标 · CatCursor（macOS / Windows）

基于 [brocketdesign/cat-cursor](https://github.com/brocketdesign/cat-cursor) 的原生桌面光标宠物与动作工坊。macOS 使用 Swift、AppKit 和 Metal。Windows 版从[原版 Windows 工程](https://github.com/brocketdesign/cat-cursor/tree/6c4a85cf945ceb73bed632f1c0c596e6c654696a/windows) 移植，使用 C#、WPF 和 Direct3D 12，保留 Direct3D 11 兼容路径。两个平台共用音效资源和自定义角色格式。

## 核心特性

1. **93 个内置角色 + 无限 DIY 捏脸**
   - 新增 51 个物种，包括家燕、奶牛、白马、树懒、鹦鹉和水母。画廊支持按中英文名称、物种和分组查找角色，保留原有的 6 个超级英雄和贴纸预设。
   - 画廊根据每个角色的轮廓、描边和地面投影计算正方形取景框，让家燕的尖翼和分叉尾等细节完整显示。自定义贴纸沿用原有取景方式。
   - **超级英雄** 包括闪电猫（Voltpaw）、烈焰狐（Emberfox）、冰霜兔（Frostbun）、撼地熊（Bouldor）、暗影猫（Duskclaw）和星尘犬（Novahound）。在菜单栏或系统托盘的「切换角色 → 超级英雄」中选择，快速移动鼠标可看到拖尾，点击可触发对应的爆发特效。
   - 在「捏脸工坊」可分别选择战衣与面罩、战衣与头套、披风、超能力和特效颜色。将「超能力」设为「无」可保留外观并关闭特效。贴纸不显示超能力。游乐场、动作预览和 24 帧 PNG 导出都支持特效。
   - 其余角色包括午夜黑猫（Midnight）、橘子虎斑（Marmalade）、燕尾绅士（Tuxedo）、三花团子（Calico）、暹罗奶茶（Siamese）、烟灰胖喵（Smoke）、绒尾赤狐（Fox）、垂耳雪兔（Bunny）、蜂蜜棕熊（Bear）、奶斑小狗（Puppy）、圣诞黑喵（Santa Paws）、萌蛙表情（Emoji）、大熊猫（Panda）、小熊猫（Red Panda）、霸王龙（T-Rex）、三角龙（Triceratops）、剑龙（Stegosaurus）、糖果粉恐龙（Pink Dino）、金鱼（Goldfish）、蓝吊鱼（Blue Tang）、公鸡（Rooster）、鹅（Goose）、大白鲨（Great White Shark）、小海豹（Harbor Seal）、水豚卡皮巴拉（Capybara）、柯基犬（Corgi）、帝企鹅（Emperor Penguin）、小海豚（Bottlenose Dolphin）、小海龟（Sea Turtle）、猫头鹰（Owl）、花蟹（Flower Crab）、绿皮蛙（Tree Frog）、小松鼠（Squirrel）、小粉猪（Pink Pig）、小刺猬（Hedgehog）与长颈鹿（Giraffe）。
   - **游鱼 · Fish** 拥有专属的身体结构：水平纺锤形鱼身、背鳍帆、胸鳍与腹鳍、以及随游动起伏的扇形尾鳍；动作改为「游泳波」而非四足行走，并配有专属的「BLUB!」气泡音效。
   - **家禽 · Poultry** 同样拥有独立身体结构：公鸡带锯齿鸡冠、肉垂、尖锐弯钩喙与两片高翘镰刀尾羽；鹅则为修长的 S 形长颈与短钝喙。两者的动作改为「踱步摇摆」，并配有专属的「COCK-A-DOODLE!」鸡鸣与「HONK!」鹅叫音效。
   - **新伙伴 · New Friends** 六个物种各有专属身体结构与动作逻辑：
     - **花蟹**：扁宽蟹壳、八条向两侧扇形张开的关节腿、两只三段式大螯与两根眼柄；侧向横移的「波浪侧行」步态。
     - **绿皮蛙**：宽扁楔形头部、鼓起的顶眼与宽嘴线；巨大的折叠后腿，以「蹲踞—弹射—滑翔」的跳跃步态前进，舌头会弹出。
     - **小松鼠**：直立蹲坐的躯干、胸前抱爪、竖起的圆耳；一条从基部到尖端都保持粗壮的巨大蓬尾，在背后拱成半圆。
     - **小粉猪**：圆钝的猪鼻盘（含两个鼻孔）、垂下的三角耳与三节卷曲的螺旋尾。
     - **小刺猬**：尖细的吻部、低伏的身形与覆满背部的尖刺（复用恐龙背刺机制，但更密更矮）。
     - **长颈鹿**：四节极长的 S 形颈链、超长细腿与蹄、头顶的骨角，以及专属的「长颈鹿斑纹」花纹。
   - 物种与动作名称随界面语言切换。支持毛色、花纹、耳型、尾型、眼型、配饰、体型滑块与自定义贴纸图片，修改即实时应用到桌面宠物。
2. **20 种程序化弹簧动作状态**
   - 覆盖待机（Idle）、散步（Walk）、奔跑（Run）、坐姿（Sit）、等待（Loading）、趴卧（Lie down）、睡觉（Sleep + 飘动 Zzz）、醒来（Wake up）、左爪/右爪/双爪（Left/Right/Both paws）、旋转摔倒（Spin & fall + 星星）、呼噜转圈（Purr & turn + 爱心）、伸懒腰（Stretch）、叫声气泡（Voice）、翻滚（Roll）、滚轮拉长（Scroll stretch）、刨地嗅探（Dig/sniff + 尘土）、轻摇（Shake gently）与剧烈摇晕（Shake hard + 晕眩水洼与蚊香眼）。
3. **骨骼视图（Show Bones）与窗口顶栏攀爬（Window Perching）**
   - 实时绘制红（脊柱）、蓝（四肢关节）、黄（末梢）关节点与虚线骨链，同时支持桌面悬浮层和控制中心预览。
   - 跟随速度决定步频和落脚位置。快速移动时，宠物以每秒最多 950 个身体坐标单位的速度追赶指针。
   - macOS 的「捏脸工坊 → 光标行为」可以选择四档系统指针大小或拖动滑块。手动调整会修改 macOS 辅助功能设置，开启「跟随系统指针大小」后只读取系统值。
   - macOS 通过 `CGWindowListCopyWindowInfo` 获取窗口，Windows 使用 Win32 和 DWM 枚举可见窗口并过滤遮挡区域。鼠标停在可用的窗口顶部时，宠物会沿顶栏巡逻或趴卧。
4. **原生 4 标签控制中心**
   - **游乐场（Playground）**：可交互微缩桌面沙盒（拖拽毛线球 + 测试窗口顶栏攀爬）、12 格动作快捷触发与实时桌面控制。
   - **捏脸工坊（Make Your Own）**：完整 DIY 外观编辑器与光标行为设置。
   - **骨骼与机制（Mechanism）**：居中动作预览台、20 动作选择器、3×3 朝向方向盘、24 帧进度条、单帧步进与 0.25x/0.5x/1x 倍速播放。
   - **精灵图（Sprite Sheet）**：实时 24 帧（6×4）网格预览，点击任意帧跳转单帧检查，支持导出 1440 × 880 的透明 PNG 精灵图。
5. **物理毛线球、真实音效与省电帧率**
   - 支持抛甩和回弹毛线球。内置 85 个 WAV 互动音效，可调节音量或静音。静止或打盹时自动降至 30fps / 15fps 节省 CPU。

## 互动玩具、语言与主题

- **玩具**　在「捏脸工坊 → 光标行为 → 闲置时的玩具」选择毛线球、发条老鼠、羽毛或毛绒小鱼，也可以选「随机」或「不玩」。默认是毛线球。选中玩具可立即预览约 8 秒。桌面宠物在鼠标静止约 12 秒后开始玩，移动鼠标或打字会中断。游乐场里可以拖拽、抛出的毛线球仍可单独使用。
- **语言**　点击控制中心顶部的对话气泡，可跟随系统或选择简体中文、英语、日语、法语、西班牙语。也可以导出模板、导入或移除[自定义语言包](Languages/README.md)。两端共用 JSON 文件，缺失的译文回退到英文。
- **主题**　点击控制中心顶部的毛线球或猫耳，在红色「毛线」和金色「猫咪部件」之间切换。主题、语言和玩具选择会在本机保存。
- **菜单**　macOS 左击菜单栏头像打开主题菜单，右击或按住 Control 点击可用完整分组菜单。Windows 左击托盘图标打开控制中心，右击打开分组菜单。

两端均调整了跟随平滑度和打字后的恢复时机。Windows 还改进了悬浮窗置顶、管理员窗口输入判断和系统指针恢复。

## 自定义角色与旧版配置

- **macOS** 的自定义角色和贴纸保存在 `~/Library/Application Support/CatCursor Studio/`。新目录还没有 `styles.json` 时，应用会从原版和旧增强版共用的 `~/Library/Application Support/Cat Cursor/` 导入角色及其引用的本地贴纸，保留旧文件。之后两边独立保存，清空自定义角色也不会重新导入。
- **Windows** 把 `settings.json`、`styles.json` 和贴纸保存在 `%APPDATA%\CatCursor Studio\`。缺少相应文件时，分别从 `%APPDATA%\Cat Cursor\` 导入旧偏好、角色及其引用的本地贴纸，保留旧目录。跨平台手动迁移角色时，请在退出应用并备份后连同贴纸一起复制 `styles.json`。图片格式支持取决于系统解码器。
- 原版 v1.3 的战衣和头套花纹编号 6、7 导入后改用 12、13。增强版的大熊猫和小熊猫花纹仍用 6、7。应用根据物种和增强版写入的 `tailKind`、`crest` 字段区分两套编号。
- 个别角色无法识别时，其他角色仍可编辑，保存时保留未识别的记录和额外字段。整个文件损坏时，捏脸工坊会提示并暂停编辑。配置在运行期间被其他程序改写时，应用会提示保存冲突，保留磁盘上的版本。
- 指定 `CATCURSOR_DIR` 可改用测试目录并跳过旧目录导入。macOS 的日常光标偏好仍使用增强版的 `local.catcursor.studio`。

## 目录结构

```text
CatCursor/
├── build.sh                  # 一键原生编译、图标生成、音频打包与 ad-hoc 签名脚本
├── README.md                 # 项目说明文档
├── Languages/                # 两端共享的语言包、翻译说明和校验脚本
├── Sounds/                   # 85 个 WAV 互动音效
├── windows/                  # Windows 原生工程、Direct3D 渲染器、HLSL 和自测
└── Sources/                  # macOS 原生工程
    ├── main.swift            # 菜单栏、全局快捷键 (⌃⌥⌘C) 与应用生命周期
    ├── Model.swift           # 光标偏好与角色编辑
    ├── Lang.swift            # 系统语言匹配、翻译回退与语言包导入
    ├── Play.swift            # 主题控件、语言选择与菜单
    ├── Toys.swift            # 闲置玩具、动作与绘制
    ├── StyleStore.swift      # 角色读写、旧版迁移与贴纸路径检查
    ├── Catalog.swift         # 新物种的名称与气泡文字
    ├── Species.swift         # 分组、体型和步态定义
    ├── SpeciesData.swift     # 51 个物种参数
    ├── RigProfile.swift      # 根据物种参数生成骨骼及图元
    ├── Style.swift           # 93 个内置角色与 DIY 样式数据模型
    ├── Pose.swift            # 20+ 种动作状态、弹簧骨骼动力学与鱼类/禽类专属姿态
    ├── Rig.swift             # 3D 投影骨骼与图元构建
    ├── Renderer.swift        # Metal 渲染管线、着色器与内存布局检查
    ├── Effects.swift         # 气泡/Zzz/爱心/星星/尘土/晕眩水洼与红蓝黄虚线骨骼
    ├── Powers.swift          # 超能力粒子、Metal 特效层与逐帧预览
    ├── CatView.swift         # Metal + CoreAnimation 实时视图
    ├── Follower.swift        # 光标追踪、窗口顶栏攀爬与行为状态机
    ├── Overlay.swift         # 桌面悬浮层、WindowPerchScanner、物理毛线球与自适应帧率
    ├── Still.swift           # 图标、缩略图与 24 帧透明 PNG 精灵图渲染导出
    ├── FramingCheck.swift    # 画廊缩略图的边界、占比和居中检查
    ├── Studio.swift          # 原生 4 标签 NSTabView 控制中心
    ├── Sounds.swift          # AVAudioPlayer 音效管理
    └── SelfTest.swift        # 逻辑自测 (--logictest)
```

## 编译与运行

macOS 的 `build.sh` 会把 `Languages/*.json` 复制到应用资源目录，Windows 工程会把相同的文件嵌入 EXE。修改翻译后可在仓库根目录运行 `python3 Languages/check.py` 检查词条和占位符。

### macOS

```bash
# 编译当前架构（Apple Silicon / Intel 自动识别）并打包 build/CatCursor.app
./build.sh

# 如需编译通用二进制 (arm64 + x86_64)
./build.sh --universal

# 启动应用
open build/CatCursor.app

# 在独立目录运行状态机、英雄特效和配置兼容自测
CATCURSOR_DIR="$(mktemp -d)" ./build/CatCursor.app/Contents/MacOS/CatCursor --logictest

# 测量落脚滑移和腾空时间，在隔离偏好域测试指针大小
./build/CatCursor.app/Contents/MacOS/CatCursor --measure summary
CATCURSOR_DIR="$(mktemp -d)" ./build/CatCursor.app/Contents/MacOS/CatCursor --pointersize

# 导出 6 个超级英雄的奔跑与点击效果预览
./build/CatCursor.app/Contents/MacOS/CatCursor --heroes build/heroes.png
./build/CatCursor.app/Contents/MacOS/CatCursor --toys build/toys.png
```

### Windows 10 / 11

目标运行环境是 64 位 Windows 和 .NET Framework 4.8。解压后保留 `Cat Cursor.exe` 和同目录的 `Cat Cursor.exe.config`，双击 EXE 打开控制中心。左击托盘图标重新打开，右击可切换角色、抛毛线球或退出。按 `Ctrl + Alt + Shift + C` 暂停或恢复。登录启动在「捏脸工坊 → 光标行为」中设置，开启后由当前用户的启动项以 `--background` 启动。移动程序目录后需重新开启。

从仓库根目录使用 .NET SDK 和 .NET Framework 4.8 开发包构建。以下命令使用 PowerShell。

```powershell
dotnet build .\windows\CatCursor.csproj -c Release -o .\windows\out
$exe = (Resolve-Path '.\windows\out\Cat Cursor.exe').Path
Start-Process $exe
```

角色和英雄粒子共用 HLSL 着色器。默认优先使用 Direct3D 12，设备初始化、着色器编译或绘制失败时自动切换到 Direct3D 11。后者在硬件设备不可用时使用系统 WARP 软件渲染。控制中心的「光标行为」页显示当前渲染器。桌面透明窗口经 GPU 回读后交给系统合成。

```powershell
# 自测使用隔离的临时配置。渲染测试输出角色、粒子 PNG 和 renderer.txt。
$p = Start-Process $exe -ArgumentList '--logictest', 'logic.txt' -Wait -PassThru
if ($p.ExitCode -ne 0) { throw '逻辑自测失败，请查看 logic.txt' }
try {
    # d3d12 强制使用默认设备，warp12 强制使用 D3D12 软件设备，均禁止回退。
    # d3d11 直接使用兼容路径。只想验证一条路径时可从列表中删去其余项。
    foreach ($api in 'd3d12', 'warp12', 'd3d11') {
        $env:CATCURSOR_RENDERER = $api
        $p = Start-Process $exe -ArgumentList '--rendertest', $api -Wait -PassThru
        Get-Content "$api\renderer.txt"
        if ($p.ExitCode -ne 0) { throw "$api 渲染自测失败" }
    }
} finally { Remove-Item Env:CATCURSOR_RENDERER -ErrorAction SilentlyContinue }
Start-Process $exe -ArgumentList '--heroes', 'heroes.png' -Wait
Start-Process $exe -ArgumentList '--toys', 'toys.png' -Wait
```

另有 `--sheet out.png`、`--chars out.png`、`--char voltpaw out.png` 和 `--icon 512 out.png`。Windows 还提供 `--icon out.ico` 和 `--studiotest shots`。**仅在隔离的测试桌面运行 `--screentest shots`**，它会替换指针、移动鼠标、点击、滚动并截屏。Windows 工作流支持手动触发，可下载程序、检查日志和截图。

### 双端渲染检查

将下列参数传给 macOS 的 `build/CatCursor.app/Contents/MacOS/CatCursor` 或 Windows 的 `Cat Cursor.exe`。前两项检查失败时返回非零退出码，Windows 还可以在参数后指定日志路径。

| 参数 | 用途 |
| --- | --- |
| `--layoutcheck` | 核对程序与着色器中的图元和渲染参数布局 |
| `--framingcheck` | 渲染全部内置角色的缩略图，逐张检查是否裁切、过大、过小或偏离中心 |
| `--thumb swallow swallow.png` | 导出家燕的画廊缩略图 |
| `--views swallow views.png` | 导出家燕的四个动作和朝向组合 |
| `--snappet pet.png swallow walk` | 在 macOS 截取独立宠物窗口，在 Windows 导出悬浮窗绘制缓冲区。两端都不会接管鼠标 |

## 上游同步记录

下表记录当前源码已核对到的上游提交。点击「查看增量」可直接比较该提交与上游分支的最新版本。

| 来源 | 上游分支 | 已核对的完整 SHA | 同步方式 |
| --- | --- | --- | --- |
| 原版 [查看增量](https://github.com/brocketdesign/cat-cursor/compare/320436985a25f86e9e4518ab54f4dce4d7f83117...main) | `brocketdesign/cat-cursor` · `main` | `320436985a25f86e9e4518ab54f4dce4d7f83117` | 按功能移植，见 `d38e9af` |
| 增强版 [查看增量](https://github.com/zsy619/CatCursor/compare/9dba98341a4f87c9bd8e6c7b83f4424ab2b3ed52...master) | `zsy619/CatCursor` · `master` | `9dba98341a4f87c9bd8e6c7b83f4424ab2b3ed52` | 双端按增量同步家燕、缩略图取景和渲染自检，保留已有的 96 字节图元布局 |

[v2.1.0](https://github.com/kalicyh/CatCursor/releases/tag/v2.1.0) 的增强版基准为 [`44292db`](https://github.com/zsy619/CatCursor/commit/44292db0655e9b378545b2306322538244c875d3)，合并至 `90b0486`，Windows 在 `f5224f1` 同步。

在本地比较时，按上表替换占位符。以下命令不会切换分支或更改 `origin`。

```bash
git fetch --no-tags https://github.com/<仓库>.git <分支>
git log --oneline <SHA>..FETCH_HEAD
git diff --stat <SHA> FETCH_HEAD
```

每次同步并验证后，更新对应行的 SHA、比较链接和同步说明。只检查更新时保留原记录。

## 开源致谢

本项目以 MIT 协议开源项目 [brocketdesign/cat-cursor](https://github.com/brocketdesign/cat-cursor) 为核心引擎底座进行深度融合与扩展，特此致谢原作者。
