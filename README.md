# 大肥鱼桌宠

**大肥鱼和金渐层，住在同一个桌面上。** 在控制台切换角色，分别设置名字与性格。大肥鱼有 115 个动作，金渐层有 36 个，也可以导入自己的动画。

**[下载 Windows x64 完整版](https://github.com/gjchenn/dafeiyu/releases/latest)**　·　[所有版本](https://github.com/gjchenn/dafeiyu/releases)

展开发布页下方的 **Assets**，选择以 `.exe` 结尾的文件。程序已内置动画、播放器、抖音助手和「我的小屋」。仓库仅用于发布版本和使用说明，网页上的 **Download ZIP** 只包含说明文档。

## 第一次使用

1. 下载 EXE，用同一版本的 `SHA256SUMS.txt` 核对文件。当前发布版未签名。首次运行会解压内置组件，建议预留 2 GB 可用空间。
2. 右键桌宠打开「桌宠控制台」。可以拖动它在屏幕上走动，也能点播动作、修改名字、调整大小和碎碎念频率。
3. 打开「API 连接」设置自己的模型。天气按需开启。启用在线功能前，请先了解模型服务商的数据处理方式。
4. 更新时从托盘退出旧版再运行新版。双角色版会沿用当前 Windows 用户已保存的设置。

## 和大肥鱼一起做什么

| 功能 | 用法 |
| --- | --- |
| 动作与互动 | 在两个角色间切换，点播内置动作，或导入 WebM、动态 GIF、APNG |
| 聊天与碎碎念 | 分别设置角色性格，结合时间、聊天话题和可选的本地天气互动 |
| 日记 | 让大肥鱼用自己的口吻记下日常见闻和感想，支持定时写作 |
| 我的小屋 | 打开预览，试试对它说「看会书」「玩会电脑」，也可自行设为动态壁纸 |
| 抖音助手 | 使用专用窗口登录，按需设置观看、休息和互动权限 |

使用抖音助手和小屋需安装 Microsoft Edge 和 WebView2 运行时。抖音登录和安全验证需本人完成。

## 隐私与账号

程序未附带个人 API 密钥、登录数据、聊天或日记。在同一 Windows 用户下使用过双角色版时，程序会沿用本机设置。在线功能会按任务将聊天、视频标题、字幕、画面或日记素材交给配置的模型。自动评论、私信和分享会用登录账号对外发送，请在开启前核对设置及许可对象。

## 素材和组件

- 大肥鱼动画来自 PC2005-cloud 的 [dsh-pet 0.4.14](https://github.com/PC2005-cloud/dsh-pet)，保留原始 WebM。角色原型「溟月」来自 B 站上善无形，女仆鲸鱼娘由 ZipZipPipe 设计。素材遵循 [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)，仅供非商业使用，公开二创请保留署名并以相同方式共享。
- 抖音助手基于 [LockyBee/dsh-douyin-agent](https://github.com/LockyBee/dsh-douyin-agent) 修改（MIT）。
- 小屋视频来自 [Yixuanmoffat/she-room](https://github.com/Yixuanmoffat/she-room/tree/978fb7daaf6a2647f1d70f96806fde09f4244d78)，已做播放适配（MIT）。
- 动画解码使用独立的 [FFmpeg 7.1](https://ffmpeg.org/releases/ffmpeg-7.1.tar.xz)（GPLv3 或更新版本），二进制文件来自 [imageio-ffmpeg 0.6.0](https://pypi.org/project/imageio-ffmpeg/0.6.0/#files)。相关许可和来源随程序提供。
