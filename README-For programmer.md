![img.png](https://assets.awbugl.top/dsp-genesisbook/icon.png)

构建星环，探索宇宙。

Constructing the Orbital Ring, Exploring the Universe.

## 意见和反馈 | Feedback and suggestions

如果您对本Mod有宝贵的意见或建议，
请加QQ群（如下）向管理员反馈，欢迎加群交流。

- 星环MOD内测群 1035445959
- 群问题答案：有机晶体

If you have any problems, please open a issue via [github](https://github.com/ProfessorCat305/Cosmogenesis-MOD).

## 如何开始

1. 在开始之前，请务必确认您对以下内容以及它们的用法都有一定了解：

* [C#语言](https://www.runoob.com/csharp/csharp-tutorial.html)
* [Harmony](https://harmony.pardeike.net/articles/intro.html)，修改游戏运行逻辑
* [BepInEx](https://thunderstore.io/c/dyson-sphere-program/p/xiaoye97/BepInEx/)
  ，5.4.18无法正确处理Harmony的部分Transpiler，由于创世大量使用Transpiler，强烈建议使用5.4.17
* DSPCore 提供原型、分页、建造栏、设置和存档接口。星环通过 `DSPCore.Multiplayer` 注册联机同步，编译时只需引用 `DSPCore.dll` 即可使用这些接口。

2. 安装 Windows .NET SDK，项目的目标框架仍为 .NET Framework 4.7.2。
3. 将 `DefaultPath.props.example` 复制为 `DefaultPath.props`，把 `DSPGameDir` 指向游戏根目录，把 `DSPCoreDir` 指向包含 `DSPCore.dll` 的目录。只编译时可以省略 `ProfileDir`。
4. 按下方命令构建。项目会用星环 Preloader 处理原版 `Assembly-CSharp.dll` 的副本，在 `obj\$(Configuration)` 中生成公开化的编译引用。

## How to start

1. Before you begin, make sure you have some understanding of the following and how they are used:

* [C# Language](https://www.runoob.com/csharp/csharp-tutorial.html)
* [Harmony](https://harmony.pardeike.net/articles/intro.html), Modify the game's runtime logic
* [BepInEx](https://thunderstore.io/c/dyson-sphere-program/p/xiaoye97/BepInEx/), 5.4.18 can't handle some of Harmony's
  Transpiler correctly, so 5.4.17 is highly recommended due to lots of Transpilers in this project.
* DSPCore provides the content, UI and save APIs. Multiplayer synchronization uses `DSPCore.Multiplayer` in `DSPCore.dll`.

2. Install the Windows .NET SDK. The projects still target .NET Framework 4.7.2.
3. Copy `DefaultPath.props.example` to `DefaultPath.props`. Set `DSPGameDir` to the game directory and `DSPCoreDir` to the directory containing `DSPCore.dll`. `ProfileDir` is optional for builds with deployment disabled.
4. Run the commands below. The build applies the Orbital Ring preloader to a copy of the vanilla game assembly and generates the publicized reference under `obj\$(Configuration)`.

## 编译注意事项

三个项目都以 .NET Framework 4.7.2 为目标。主插件用 C# 9 设置旧存档块的读取上限。Preloader 单独引用 BepInEx 5.4.17 使用的 Mono.Cecil 0.10.4，与主插件共用 `preloader/Version.cs` 中的版本号。

如果省略 `DSPCoreDir`，项目会先查找 `..\DSPCore\DSPCore\bin\$(Configuration)\DSPCore.dll`。如果找不到，项目会依次尝试同一项目的 Debug 输出和 `BepInEx\plugins` 下的 `DSPModding-DSPCore`、`DSPCore` 目录。星环构建只读取这个 DLL，运行时由 DSPCore 包提供插件和补丁。

请在 Windows 终端中进入仓库根目录后执行以下命令。

```powershell
dotnet restore ProjectOrbitalRing.sln
dotnet build ProjectOrbitalRing.sln --no-restore -c Debug -p:DeployOnBuild=false
dotnet build ProjectOrbitalRing.sln --no-restore -c Release -p:DeployOnBuild=false
```

`DeployOnBuild=false` 只生成各项目的编译产物，不复制到游戏或发布目录。不指定该参数时，`DeployMod` 和 `DeployPreloader` 会在构建完成后复制插件、patcher、资源与发布说明，发布目录默认为仓库下的 `release`。构建前应确认本地 Profile 和发布路径。构建 Packer 不会自动运行打包程序。

游戏更新后再构建，项目会根据游戏程序集和注入源码的修改时间重新生成引用。也可以传入 `-p:GameAssemblyPath="完整 DLL 路径"`，指定已公开化且包含星环注入字段的程序集。

主项目的 `System` 和 `mscorlib` 必须引用 `DSPAssemblyPath` 中的游戏版本；游戏提供的 `Array.Fill`、`Dictionary.TryAdd` 等 API 超出了标准 net472 参考库的范围，这两项不能作为普通的冗余系统引用删除。其他系统引用由 SDK 或目标框架提供。

使用完整 `dotnet build` 会自动准备和嵌入资源，不再需要手动串联 `ResolveReferences`、`PrepareResources`、`Compile`。最终主 DLL 应包含唯一的 `ProjectOrbitalRing.data.strings.json` 词表和轨道模型资源，新增资源时应保持运行代码使用的完整名称。

开始修改联机或译文前，阅读 [联机与多语言维护](docs/multiplayer-and-localization.md)，遵循其中的同步范围、词表增删和验证要求。
