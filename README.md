# 坤坤桌宠

一只会打篮球、跳舞的二次元小黄鸡。使用 C# 和 WPF 制作，在 Windows 桌面上运行。

## 怎么玩

- 启动时随机播放太空步或虚空裂隙入场。
- 待机满 20 秒后自动表演。首轮随机选打篮球或旧版舞蹈，之后交替播放。
- 点击画面中的篮球播放新版舞蹈。按住角色拖动可以更换桌宠位置。
- 右键选择「回去练习」。坤坤随机表演敬礼飞天或念力篮球，之后退出。

## 从源码运行

在 Windows 上安装 .NET 9 SDK，在项目根目录运行下列命令。

```powershell
dotnet run --project desktop/Kunkun.Desktop.csproj
```

如需给 Windows x64 用户制作随附 .NET 运行时的测试包，先发布程序，再压缩整个输出目录。

```powershell
dotnet publish desktop/Kunkun.Desktop.csproj -c Release -r win-x64 --self-contained true -o 发布包/win-x64
```

## 动作素材

- `desktop/assets/actions/` 保存舞蹈与入场、离场动作的时间轴和透明贴图。
- `desktop/assets/effects/` 保存聚光灯、虚空裂隙和念力光效的配置。
- `desktop/tools/` 提供动作时间轴生成脚本，运行脚本需要 Python 和 Pillow。
- [框架定稿](框架定稿.md)记录动作格式。[后续计划](后续计划.md)跟踪待做功能。
