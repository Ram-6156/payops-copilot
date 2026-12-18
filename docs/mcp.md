# Using the tools from Claude Desktop, Claude Code, Cursor or VS Code (MCP)

`PayOps.McpServer` exposes the copilot's 7 **read-only** investigation tools over MCP (stdio):

`failure_hotspots`, `stuck_pending_payments`, `duplicate_webhooks`, `payout_refund_failures`,
`merchant_overview`, `get_payment`, `search_runbooks`

`ProposePayoutRetry` is deliberately not exposed: changes only go through the API's approval flow.

## Build

```bash
dotnet build src/PayOps.McpServer -c Release
```

It reads `appsettings.json` next to the exe (Postgres on `localhost:5433`, Ollama on `localhost:11434` for runbook search).
Postgres must be running (`docker compose up -d`) and seeded.

## Claude Desktop

Add to `claude_desktop_config.json` (use your own path):

```json
{
  "mcpServers": {
    "payops": {
      "command": "D:\\Visual Studio Projects\\PayOpsCopilot\\src\\PayOps.McpServer\\bin\\Release\\net10.0\\PayOps.McpServer.exe"
    }
  }
}
```

## Claude Code

```bash
claude mcp add payops -- "D:/Visual Studio Projects/PayOpsCopilot/src/PayOps.McpServer/bin/Release/net10.0/PayOps.McpServer.exe"
```

Then ask, for example: *"Use the payops tools: were there any payment failure spikes this week, and what does the runbook say to do?"*
