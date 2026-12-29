# 从源码构建 v1.8.2.12

只想运行桌宠，请用 [下载与安装教程](README.md)。下面的步骤供修改或验证大肥鱼源码时使用。

## 目录

| 路径 | 内容 |
| --- | --- |
| `desktop/` | 单角色桌宠、WPF 控制台、托盘、聊天、媒体解码和离线测试 |
| `studio/` | 日记、绘画接口、视频助手、WebView2 桥接、上游适配与测试 |
| `room/` | 可选的小屋宿主、场景播放器、主屏壁纸和挂画 |
| `vendor.zip` | 未修改的上游抖音运行包、SDK、缩略图、图标、地名索引、运行库校验信息及许可 |
| `build.ps1` | 校验、准备资源、打包、编译和测试入口 |

**此版本的构建依赖两份已发布的 EXE 作为资源包。** 为避免仓库中重复存放大文件，115 个 WebM、FFmpeg、Node.js 和小屋视频随 [本版本附件](https://github.com/gjchenn/dafeiyu/releases/tag/v1.8.2.12) 分发。根脚本核对固定的 SHA-256 后，用 .NET 读取程序集资源，不启动下载的桌宠或小屋。桌宠、小屋和助手适配逻辑均从仓库源码重新构建。没有这两份资源包时，单独的源码 ZIP 不能完成本构建流程。

## 环境

- Windows x64，PowerShell 7 x64（`pwsh`），系统 .NET Framework 4.8 和 WPF，需有 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`。
- 在 PATH 上提供 `python`，使用 Python 3.7 或更新的版本。构建脚本使用标准库，不需要另行安装 npm 包。
- 建议使用简短的本地目录，预留 3 GB 以上空间。桌面回归测试需要交互式 Windows 会话和 Microsoft Edge。运行日记、助手和小屋需要 WebView2。
- 不需要真实聊天、绘画密钥或抖音登录信息。

## 编译

在仓库根目录的 PowerShell 中任选一种方式。

**联网获取固定版本的资源**

```powershell
pwsh -NoProfile -File .\build.ps1 -Download
```

**使用已下载的资源**

将 `Dafeiyu.exe` 和 `Dafeiyu-Room.exe` 放在同一目录，保留原名。可以使用仓库根目录下的 `assets`，也可以指定路径。

```powershell
pwsh -NoProfile -File .\build.ps1 -AssetsDirectory 'D:\Dafeiyu\assets'
```

脚本每次在 `build\<随机标识>\` 创建独立工作目录，完成后打印路径。主程序在 `desktop\Dafeiyu.exe`，独立小屋在 `room\Dafeiyu-Room.exe`。需要联动时将两个文件放入同一发布目录。重新编译会产生新的程序集标识或时间戳，生成文件的摘要不一定和发布附件相同。

## 验证

```powershell
pwsh -NoProfile -File .\build.ps1 -AssetsDirectory .\assets -Test
```

测试会验证冷启动资源解压和修复、桌宠窗口定位、改名、模拟聊天、115 个动作共 27,214 帧的解码、日记绘画设置与模拟生成、小屋联动、定时任务、观看节奏和兴趣更新。视频测试用本地样例，绘画测试向临时回环地址发模拟请求。不会测试真实账号的点赞、评论、私信或分享。

- 如果提示摘要不符，确认附件与此版本一致，重新下载完整文件。不要跳过校验。
- 如果缺少 `node.exe`、`studio.zip` 或媒体，请从根目录运行脚本，避免直接运行子目录中的内部构建步骤。
- `studio/package.py` 以固定版本的上游程序为输入。更新上游后应逐项检查适配逻辑、回归用例和第三方许可。
- 根脚本只使用项目文件和指定附件。请勿把个人配置、打包临时目录、模型密钥、专用浏览器资料、聊天与日记上传到仓库。
