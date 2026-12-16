# Digital.Workstation

使用 Avalonia + Prism 实现一个跨平台的多功能工具箱（模块化架构）。

## 技术栈

- .NET 10（见 global.json）
- UI：Avalonia Desktop。在“设置 → 常规 → 界面字体”中选择本机已安装的字体，保存后立即应用到整个界面。默认跟随系统，已选字体被卸载时也会回退到系统默认字体。
- 框架：Prism.Avalonia + DryIoc（DI / 模块化 / EventAggregator）
- MVVM：CommunityToolkit.Mvvm
- 日志：Serilog（控制台输出）

## 解决方案结构（Projects）

- Launcher：应用入口与启动引导（启动 Avalonia App、动态程序集解析）
- Core/
	- Abstractions：抽象层（如窗口管理 IWindowManager）
	- Common：通用基础设施（IoC 容器桥接、Logger、Events 共享事件契约与负载）
	- Services：基础服务实现（窗口管理、配置持久化、设置、插件发现与启动选择）
	- Framework：基础框架与启动编排（FrameworkApplication、Shell 布局、贡献扫描、MVVM 自动定位）
	- UIPackage：UI 资源包（聚合 Semi、Ursa 等第三方主题为统一的应用主题 WorkstationTheme）
- layouts/
	- Workstation 提供五区布局和主标签页，是默认主窗口。
	- ToolBox 提供卡片首页、可收起的工具栏和工具工作区。两个项目各自拥有 Application 和主窗口，共用模块与插件服务。
- Modules/
	- DashBoard：启动台（DashBoardWindow 进度窗）：显示核心服务初始化与逐模块加载进度（模块名 + i/N），模块失败时提供"继续（跳过）/退出"；另向状态栏贡献"启动台"条目

- Plugins/
	- [Clash](Plugins/Clash/) 提供本地代理。订阅侧栏和节点列表在 `Views/`，端口与内核设置面板在 `Settings/`，界面状态和命令在 `ViewModels/`，代理服务和内核管理在 `Services/`，中英文文案在 `Resources/`。
	- [MailReader](Plugins/MailReader/) 提供 IMAP 和 POP3 邮件阅读。`Accounts/` 负责账户设置与凭据，`Inbox/` 负责收信、缓存和列表，`Reading/` 负责正文解析与显示，`Attachments/` 负责附件展示与保存。阅读原型和本地化文案分别在 `Prototype/` 和 `Resources/`。

## 目录结构说明

C# 文件的命名空间由项目的 `RootNamespace` 加上文件所在的相对目录组成。项目根目录直接使用 `RootNamespace`。例如，`Plugins/Clash/Views/ClashView.axaml.cs` 使用 `DigitalWorkstation.Clash.Views`，对应 XAML 的 `x:Class` 为 `DigitalWorkstation.Clash.Views.ClashView`。

- Build/：统一的 MSBuild 配置（输出目录、依赖 DLL 归档/裁剪等）
- Core/：跨模块共享的“核心库”（抽象、框架、模型、基础设施）
- layouts/ 包含独立的主窗口布局项目。Modules/ 包含两个布局共用的 Prism 功能模块。
- Plugins/：启动时扫描发现的插件项目；每个插件沿用 IModule 生命周期并通过 [Plugin] 标记入口
- Launcher/：启动器（WinExe），负责启动 Avalonia + 预处理程序集加载
- Output/：编译输出目录（Debug/Release 会写入此处）
- Directory.Build.props / Directory.Build.targets：对整个解决方案生效的构建配置入口
- Digital.Workstation.slnx：解决方案文件

## 启动与模块加载流程（概览）

1. 入口：Launcher/Program.cs → Launcher.Initialize() / Launcher.Run(args)
2. 启动器：Launcher/AssemblyLoader.cs
	 - Release 下会预加载关键 DLL，并注册 AssemblyResolve，按目录（core / libraries / modules / runtimes）动态解析依赖
	 - Debug 使用平铺输出，依赖由默认加载流程解析。
3. `Launcher.BuildAvaloniaApp()` 读取 `launcher.layout`。框架从布局目录的 DLL 元数据发现 `IMainWindowLayout` 实现，并加载选中的入口。已有的 Application 保留自己的启动流程，普通布局类由框架调用 `CreateMainWindow()`。
4. 框架层：Core/Framework/FrameworkApplication<TWindow>
	 - 初始化 IoC（DryIoc/Prism 容器桥接）
	 - 注册 IWindowManager（FrameworkWindowManager）
	 - 配置 ViewModelLocator：按 Views ↔ ViewModels 的命名/目录约定自动绑定
	 - 抑制 Prism 同步 InitializeModules 一次性加载，模块改由启动序列逐模块异步加载（[ADR-0004](https://github.com/Ailurus-2233/Digital.Workstation/blob/main/docs/adr/0004-startup-sequence.md)）
5. 启动序列（OnFrameworkInitializationCompleted，[ADR-0004](https://github.com/Ailurus-2233/Digital.Workstation/blob/main/docs/adr/0004-startup-sequence.md)）
	 - 初始化核心服务：登记主窗口、显示启动台（DashBoardWindow）、校验模块目录
	 - 逐模块异步加载：逐模块发布 StartupProgressEvent（阶段名 + 模块名 + i/N）；单模块失败时发布 ModuleLoadFailedEvent，启动台显示错误并经 StartupFailureActionEvent 回报"继续（跳过该模块）/退出"决策
	 - 就绪：启动台自动关闭，MainWindow 设为桌面生命周期主窗口并显示，无需手动操作
6. 两个 Application 均注册 DashBoardModule、SettingsModule 和 NotifyPanelModule。框架统一发现插件。

## 切换主窗口布局

打开 **设置 → 通用设置 → 常规 → 主窗口布局**，选择已安装的布局，保存后重启。每次展开下拉框都会刷新选项。切换不会重置工作站的面板布局或插件配置。

同一页的 **界面配色** 是两个布局中唯一的配色切换入口。默认提供孔雀青、陶土纸、暮紫和原版，首次使用孔雀青。选中方案即可预览整个窗口。点击「保存」会记住选择；未保存时离开设置页会恢复已保存的配色。

### 修改或新增配色

编辑 **与 `settings.json` 同目录的 `palettes.json`**，保存文件后，正在运行的窗口会自动更新，无需重启。Windows 路径为 `%APPDATA%\Digital.Workstation\palettes.json`。首次启动时，若用户目录中没有该文件，会先尝试从旧版启动器旁导入已有配色，否则按[内置模板](Core/UIPackage/palettes.json)生成。之后两个布局都读取用户目录的文件，构建和升级不会覆盖它。

- **微调颜色**：在目标方案的 `colors` 里改 `#RRGGBB` 值。`canvas`、`rail`、`nav`、`card` 分别控制工作区、侧栏、导航栏和卡片底色；`line` 是边框，`ink` 和 `muted` 是主要及次要文字，`hover` 和 `active` 是悬停及选中背景，`accent` 和 `secondary` 是两种强调色。`overrides` 可选，用于覆盖单个控件资源的颜色，详见「原版」。
- **新增方案**：复制「孔雀青」的完整对象，作为数组中的新项。把 `id` 改为唯一标识（例如 `SeaGlass`），把 `name` 改为显示名（例如「海玻璃」）。`nameEn` 是可选的英文显示名，`variant` 取 `Dark` 或 `Light`。保存文件后即可在设置的「界面配色」中选择新方案。
- `settings.json` 的 `appearance.palette` 只保存所选方案的 `id`。改名、改色可保留原 ID。若删除当前方案，应用优先显示孔雀青，其次取文件中第一套有效方案。
- 运行中保存的文件通过校验后才会替换当前配色。若正在编辑的文件不完整或有无效条目，窗口保留上次有效配色，修正并再次保存即可。启动时，单项缺字段、颜色无效或 ID 重复时，应用跳过该项（重复时保留第一项）。若无法创建或读取配置文件、JSON 语法错误或整份文件没有有效方案，则使用随程序内置的四套方案，已有文件会保留。用终端启动可看到错误位置或原因。

### 投放新的布局 DLL

1. 在 .NET 10 类库中引用与宿主匹配的 Core/Framework。导出一个公开、非抽象、有公共无参构造函数的 `IMainWindowLayout` 实现。每个 DLL 只提供一个布局入口。例如：

   ```csharp
   using Avalonia.Controls;
   using DigitalWorkstation.Core.Framework.Layout;

   public sealed class MyLayout : IMainWindowLayout
   {
       public Window CreateMainWindow() => new Window { Title = "我的工具" };
   }
   ```

2. Debug 时将可信的布局 DLL 与 Launcher 放在同一目录。Release 时放入启动器旁的小写 `layouts/`。两种配置都只发现对应目录顶层的布局 DLL。宿主未提供的托管依赖可以与布局 DLL 一同部署。
3. 展开主窗口布局下拉框。新布局默认显示程序集简名，如 `MyLayout`。以 `DigitalWorkstation.` 开头的名称会去掉此前缀，已有的 `Workstation` 和 `ToolBox` 配置继续有效。

升级 Release 时，将已有布局移入 `layouts/`。如果启动器根目录还留有同一程序集的副本，.NET 可能优先载入根目录的版本。

简单布局由框架显示其返回的窗口。需要工作站的 Prism 模块、插件和设置页时，可像 ToolBox 一样继承 `FrameworkApplication<TWindow>`。扫描只读取元数据，无须登记枚举、修改 Launcher 或执行未选布局的代码。

Windows 用户也可以在关闭程序后编辑 `%AppData%\Digital.Workstation\settings.json` 中的 `"launcher.layout"`，填入布局标识并保留其他键。已选布局被移除时，优先使用 Workstation，其次使用按标识排序的第一个可用布局。标识冲突的布局不列入选项，没有可用布局时会报告启动错误。

## 构建与运行

前置：安装 .NET SDK 10（global.json 固定 10.0.101，允许 rollForward: latestMajor）。

- 还原：
	- dotnet restore Digital.Workstation.slnx
- Debug 运行（开发调试）：
	- dotnet run --project Launcher/Launcher.csproj -c Debug
- Release 构建（生成可分发的目录结构）：
	- dotnet build Digital.Workstation.slnx -c Release

Launcher 自动为 Plugins/**/*.csproj 建立只参与构建的项目引用，因此 dotnet run 或 IDE 启动 Launcher 时也会构建插件；这些引用不把插件作为宿主的编译引用或运行时依赖。Release 也可单独执行 dotnet build Launcher/Launcher.csproj -c Release，再启动 Output/Release/Launcher.exe。

### AXAML 设计预览

先构建与 IDE 当前配置一致的解决方案。Visual Studio 和 Rider 的 Avalonia 预览器使用 `Designer` 作为桌面预览项目，F5 运行工作站仍选 `Launcher`。如果预览器没有自动选中项目，请在预览器的项目选择器中选择 `Designer`。新增模块或插件后重新构建预览项目。

预览程序集按配置平铺在 `Output/Designer/Debug/` 或 `Output/Designer/Release/`，与工作站运行目录分开。Designer 使用内置配色和系统字体，不启动业务服务。依赖运行时数据的区域可能为空。如果构建提示预览 DLL 被占用，关闭对应的预览页，重新构建后再打开。

## 输出目录（Output/）说明

Build/Base.props 统一将输出写入解决方案根目录的 Output/$(Configuration)/；从解决方案或单独的 .csproj 构建都使用此路径。旧版本构建留在项目目录内的 Output/ 可直接删除。

- Output/Debug/
	- Workstation、ToolBox 和自行安装的布局 DLL 与 Launcher 平铺在本目录。
	- 宿主、模块、插件和依赖 DLL 平铺，插件发现仅扫描程序根目录的 DLL，并通过插件加载上下文解析私有依赖；同名多版本依赖隔离在 Release 验证
- Output/Release/
	- layouts/ 包含 Workstation、ToolBox 和自行安装的布局 DLL。
	- Launcher.exe / Launcher.dll：启动器输出通常在该目录根部
	- core/：Core 项目输出（DigitalWorkstation.Core.*）
	- modules/：Modules 项目输出（DigitalWorkstation.*）
	- plugins/<项目名>/：每个插件自己的入口 DLL、.deps.json、私有依赖 DLL、资源与 runtimes/ 资产
	- libraries/：宿主 NuGet 依赖按“包名前缀”归类复制（例：Serilog/*）
	- runtimes/：保留 linux-x64 / osx / win-x64，其余运行时目录会被移除

说明：Release 下 Build/ManageDlls.targets 只归档和清理宿主项目的依赖。Plugins 项目保留 SDK 生成的私有依赖布局，由独立加载上下文解析；Build/Plugins.targets 按 Build/PluginSharedAssemblies.txt 排除宿主共享框架及其 native 资产的重复复制。插件共用宿主的 .NET 运行时与共享契约，私有依赖从自身目录加载。

## 如何新增模块（最小步骤）

1. 在 Modules/ 下新增一个工程（建议引用 Core/Framework 与必要的 Core/* 项目）。
2. 实现 Prism 的 IModule（RegisterTypes / OnInitialized）。
3. 在需要该模块的 Application 的 `ConfigureModuleCatalog` 中调用 `AddModule<YourModule>()`。两个布局都需要的模块在两处注册。
4. dotnet build -c Debug 或 Release 验证模块加载。

## 如何新增插件（最小步骤）

插件视图通过 Prism 获取依赖，使用 CommunityToolkit.Mvvm 的可观察属性和命令绑定交互。独立页面可以启用 Prism 的 `ViewModelLocator`。宿主传入设置草稿或邮件文档时，视图保留该数据上下文，内部表单或阅读区域绑定自己的 ViewModel。焦点、滚动、系统文件选择器和控件绘制由视图处理。

1. 在 Plugins/<插件名>/ 下新增 net10.0 类库项目，引用 Core/Abstractions 与所需的 Core/Framework 等宿主项目。
2. 在入口 DLL 中声明唯一一个带 [Plugin] 标记的公开 IModule 实现；RegisterTypes / OnInitialized 与 Modules 中的模块一致。无需在 WorkstationApplication 中调用 AddModule。
3. 构建设置会自动启用 EnableDynamicLoading、依赖清单与私有依赖复制；如需在 IDE 解决方案树中展示项目，将其加入 Digital.Workstation.slnx 的 /Plugins/ 文件夹。
4. 执行 Debug 启动命令验证插件被发现；再执行 Release 构建并启动，验证 plugins/<插件名>/ 中的依赖和资源能正常加载。MailReader 加载成功后，主要侧边栏显示邮件阅读入口。

分发插件时复制整个 plugins/<插件名>/ 目录，保留 .deps.json 与 runtimes 子树；替换或移除插件后重启应用生效。共享清单是构建过滤和运行时共享的同一事实来源：第三方库使用宿主实际携带的精确程序集名，并列出共享栈的 native package ID；仅 Core 契约保留前缀规则。Serilog.Sinks.File 等宿主未携带的扩展仍是插件私有依赖。修改宿主插件契约或 UI 依赖边界时同步检查该清单。

主标签页的右键菜单由宿主提供「关闭」「关闭其他」「全部关闭」。页面可以在根控件上调用 `TabMenu.SetItems(this, actions)`，也可以在 XAML 根控件上绑定 `menus:TabMenu.Items="{Binding TabActions}"`（`menus` 对应 `DigitalWorkstation.Core.Framework.Menus`）。每个 `TabMenuAction` 指定标题、命令、组名、组序和项序，可选传入命令参数。同组使用相同的组名和组序，数值越小越靠前。每次打开菜单时读取该页面的配置。

可编辑页面可以在根控件上绑定 `layout:TabEditing.Editor="{Binding}"`（`layout` 对应 `DigitalWorkstation.Core.Framework.Layout`）。绑定对象实现 `IEditableTab`，通过 `HasUnsavedChanges` 的属性通知控制标签标题旁的圆点，用 `ClosePrompt` 提供本页的关闭提示，用 `SaveChangesAsync()` 保存草稿并返回是否成功。

每次编辑都要递增 `DraftVersion`。批量关闭时，若用户在确认放弃后再次编辑该页，宿主会就新版本重新询问。页面自带保存按钮时，通过 `PendingSave` 暴露正在执行的保存任务，宿主会等它完成再决定是否关闭。取消或保存失败会保留整批标签。重复打开有草稿或正在保存的文档会激活原标签并保留其编辑器。

## 邮件阅读（IMAP / POP3）

在设置的“邮件阅读”组选择 IMAP 或 POP3，填写收信服务器、端口、TLS 方式、邮箱地址和登录码（客户端授权码），点击“认证”。认证成功后保存连接设置。登录码默认仅用于本次会话，勾选“记住登录码”后会写入系统安全存储。更换连接信息后需重新输入登录码。可随时点击邮件列表右上角的刷新图标收信。应用启动时先读取缓存再自动刷新，运行期间每5分钟刷新一次；手动刷新与自动刷新不重叠。连接仅支持 TLS on connect 或必须成功升级的 STARTTLS，并使用系统证书验证。当前支持 IMAP / POP3 手动读取：取服务器顺序最近 100 封，再按邮件时间降序显示；IMAP 只读打开收件箱，不改变已读标记；POP3 使用 UIDL 稳定识别邮件，缺失或重复标识会明确报错。两种协议均不发送删除命令。切换协议后请手动填写对应端口和其他参数。HTML 正文转换为 Avalonia 原生阅读控件，保留段落、标题、粗体／斜体、列表层级、引用和表格文字；复杂布局按文档顺序简化。段落文字可选择复制，网页链接以实际地址按钮交给系统浏览器打开。只解码当前邮件的 cid 栅格图片，远程或本地路径图片显示占位，不加载外部资源或执行脚本。附件通过系统保存对话框选择位置；为避免覆盖，已存在的文件名会被拒绝，请选择新名称。

连接字段沿用 settings.json，密码不进入普通设置或日志。安全存储由 ICredentialStore 替换：Windows 使用当前用户 DPAPI 加密文件，macOS 使用系统 Keychain，Linux 使用 Secret Service 的 secret-tool（密码经标准输入传入，需系统提供该命令）。存储不可用、锁定或拒绝访问时界面明确提示会话模式，重启需重新输入。凭据按协议、服务器、端口、TLS 和用户名隔离，修改连接设置会取消请求并清空列表；如需更新已保存的登录码，请在设置中勾选“记住登录码”并重新认证。

本地缓存位于用户应用数据目录的 Digital.Workstation/mail-cache，每个连接身份独立保存最多100封正文、内嵌图片及附件元数据，凭据不进入缓存。离线重启可阅读缓存，未缓存附件需联网刷新后保存；用户另存文件不参与缓存淘汰。缓存写入先完成临时文件再替换旧快照，失败保留旧缓存并提示；插件停用或退出会停止轮询、取消在途请求。Windows 编译不能替代 macOS/Linux 的运行验证。首次从 Sample 升级时，构建会删除已知旧 Sample 入口产物，避免增量输出再次发现示例插件。

## Clash 本地代理

打开设置页的「Clash 代理」分组。内核管理行显示插件目录中的安装状态和本机内核版本，右侧可下载、更新或删除内核。每次启动工作站后第一次加载订阅时，插件从 MetaCubeX/mihomo 的 GitHub Releases 检查最新稳定版，在校验发布包的 SHA-256 后将内核安装到插件程序集旁。已有相同发布包时直接复用，网络不可用时可使用已安装的版本。删除会停止本地代理并保留订阅；再次下载后可继续使用。插件使用独立的内核进程和配置目录。

选中活动栏的「Clash 代理」展开侧栏，点击「节点列表」打开或切回对应的主标签页。列表展示节点的名称、订阅来源、最近一次订阅更新时间和通信延迟。侧栏点击「添加订阅」并保存链接；每张订阅卡片可刷新、编辑或删除，「全部刷新」会依次更新所有来源。按节点名或订阅名搜索，按来源和最近测速状态筛选，或按延迟排序。选择节点，点击「使用所选节点」，再启动代理。

HTTP 与 SOCKS5 默认共用 127.0.0.1:7897。端口可在设置页的「Clash 代理」分组修改，客户端自行指定代理地址。关闭侧栏后仍可使用代理；正常退出工作站时停止，下次启动恢复上次保存的状态。订阅链接和节点缓存保存在当前用户的 Digital.Workstation/Clash 配置目录中。
