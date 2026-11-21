# SRDebugger Options Extend

在不覆盖 StompyRobot / SRDebugger 源文件的前提下，增强游戏内 Options 页。导入后 Play 即可用。

## 依赖

工程里已安装官方 **SRDebugger**（含 `StompyRobot.SRDebugger`、`StompyRobot.SRF` 程序集）。

本包不会替换 `OptionsTabController.cs` 或其它 vendor 脚本。运行时找到原 Options 页组件，复制预制体引用，再换成 `ExtendedOptionsTabController`。

## 接入

任选一种：

```
# UPM file 引用
Packages/manifest.json 增加：
"com.networm.srdebugger-options-extend": "file:D:/Issues/20261121-SRDebugger-Options-Extend/SRDebugger-Options-Extend"
```

或把本仓库拷进 `Packages/` / `Assets/`。

不要把本包内容覆盖进 `Assets/.../StompyRobot/SRDebugger/`。

## 行为

- **页签归类**：根菜单「功能列表」按分类进入，详情页顶部有「返回」。
- **搜索**：Options 顶部输入框，按选项显示名忽略大小写过滤，结果按分类分组。
- **Pin**：分类详情与搜索结果可 Pin。再次打开不会把已 Pin 项清掉。
- **负数 Sort 置顶**：`[Sort(-1)]`（或更小）的选项出现在根菜单分类导航上方，自适应宽度，可 Pin。
- **二级路径**：`[Category("活动/卡牌活动")]` 时，根菜单只出现「活动」，再点进去才是「卡牌活动」。返回回到上一级。

## 写法

```csharp
[Category("活动/卡牌活动"), DisplayName("打开主界面"), Sort(1)]
public void OpenCardActivity() { }

[Category("系统"), DisplayName("发送Log"), Sort(-1)]
public void SendLog() { }
```

叶子分类仍用单个字符串；需要下钻时用 `/` 分层，不要改 SRDebugger 自带脚本。
