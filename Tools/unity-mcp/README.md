# Unity MCP 命令行封装

`unity.ps1` 是 Unity 编辑器内嵌桥接包 `Packages/com.yys.unity-mcp-bridge`（v0.8.0）的 PowerShell 客户端，用来让 AI / 脚本直接驱动 Unity 编辑器。

## 用法

```powershell
$cli = 'C:\Users\Administrator\Desktop\MidnightMuseum\Tools\unity-mcp\unity.ps1'

& $cli health                       # 桥接状态、权限开关
& $cli list                         # 全部命令与参数速查
& $cli project.getInfo              # 工程/编译/播放状态
& $cli hierarchy.list '{"maxDepth":2}'
& $cli scene.getActive
& $cli viewport.screenshot '{"target":"GameView","width":1280,"height":720}'
```

## 规则

- 语法：`unity.ps1 <command> [paramsJson]`，paramsJson 用单引号包住 JSON；无参数可省略或传 `'{}'`。
- 可选参数：`-Project <路径>`（默认按脚本位置推出工程根目录）、`-Port <n>`（默认在 8765–8775 中按 `/health.projectPath` 自动匹配）、`-Compact`（输出原始单行 JSON）。
- 退出码：0 成功；2 桥接返回业务错误（stderr 首行 `ERROR <CODE>: <message>`，随后是 details）；3 桥接未启动或属于其他工程。
- 令牌自动从 `<工程>\Library\UnityMcp\bridge.token` 读取，随请求头 `X-Unity-Mcp-Token` 发送，无需手动配置。
- 截图保存在 `<工程>\Library\UnityMcp\Screenshots\`（保留最近 20 张）。

## 依赖

- Unity 编辑器已打开本工程，`Tools > Unity MCP` 中 Bridge 处于运行状态（编辑器加载时自动启动）。
- 写入类命令受 `Tools > Unity MCP` 面板中的开关控制（默认全部开启）：允许删除场景对象、允许写资产、允许删除资产、允许写脚本、要求认证令牌。