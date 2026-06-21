# План: C# .NET 10 библиотека для DeepSeek + Skills + MCP + Агент

## Context

Библиотека на .NET 10, объединяющая:
1. Доступ к моделям DeepSeek (список моделей + чат, включая `deepseek-reasoner`).
2. Claude-style **Skills** (папки с `SKILL.md`) с прогрессивным раскрытием.
3. Подключение **MCP-серверов** (stdio + HTTP/SSE) и проброс их инструментов в модель.
4. **Агентский цикл** (tool-calling loop) и обычный чат.
5. Запуск с выбранной моделью.

Плюс юнит-тесты и максимально простое WinForms-демо.

Каталог `H:\DeepSeekMcpSkills` — greenfield. Установлен .NET SDK 10.0.300.

### Фундамент (согласовано)
Строим на готовой экосистеме .NET, а не с нуля:
- **DeepSeek** — через `Microsoft.Extensions.AI.OpenAI` (DeepSeek OpenAI-совместим):
  `OpenAIClient` с endpoint `https://api.deepseek.com/v1` → `IChatClient`.
- **Tool-loop** — `Microsoft.Extensions.AI` `FunctionInvokingChatClient`
  (`ChatClientBuilder().UseFunctionInvocation()`), автоматический цикл вызова инструментов.
- **MCP** — `ModelContextProtocol` SDK (1.4.0): `McpClient` (stdio + HTTP/SSE),
  `ListToolsAsync()` → `McpClientTool` (это уже `AIFunction`) → кладём в `ChatOptions.Tools`.
- **Skills** — пишем сами (готового пакета под .NET нет): загрузчик `SKILL.md` +
  инструмент `use_skill` как `AIFunction`.

Все инструменты (MCP + skills) — единый тип `AIFunction`, что даёт бесшовную интеграцию
с tool-loop.

## Структура решения

```
DeepSeekMcpSkills.sln
 ├─ src/DeepSeek.Agents/               (net10.0)         — библиотека
 ├─ tests/DeepSeek.Agents.Tests/       (net10.0, xUnit)  — тесты
 └─ demo/DeepSeek.Agents.WinFormsDemo/ (net10.0-windows) — демо
```

Корневой namespace: `DeepSeek.Agents`.

## src/DeepSeek.Agents — компоненты

### 1. DeepSeek-доступ (`DeepSeek/`)
- `DeepSeekClientFactory`:
  - `IChatClient CreateChatClient(string model)` — `OpenAIClient(ApiKeyCredential,
    new OpenAIClientOptions { Endpoint = https://api.deepseek.com/v1 })`
    `.GetChatClient(model).AsIChatClient()`, обёрнутый в
    `ChatClientBuilder().UseFunctionInvocation().Build()`.
  - `Task<IReadOnlyList<DeepSeekModel>> ListModelsAsync(ct)` — тонкий `GET /models`
    через `HttpClient` (модели: `deepseek-chat`, `deepseek-reasoner`).
- `DeepSeekOptions`: ApiKey (или env `DEEPSEEK_API_KEY`), BaseUrl (default
  `https://api.deepseek.com/v1`).

### 2. Skills (`Skills/`) — Claude-style, своя реализация
- `SkillLoader`: сканирует каталоги, читает `SKILL.md`, парсит YAML-frontmatter
  (`name`, `description`, опц. `version`) минимальным собственным парсером + тело-инструкции.
- `Skill`: Name, Description, Instructions, Directory.
- `SkillRegistry`:
  - формирует фрагмент системного промпта со списком доступных skills (name + description);
  - отдаёт `AIFunction use_skill(name)` (через `AIFunctionFactory.Create`), который
    возвращает полные инструкции skill (прогрессивное раскрытие); skill может ссылаться на
    файлы из своей папки.

### 3. MCP (`Mcp/`) — через `ModelContextProtocol`
- `McpServerConfig`: `Name`, `TransportKind` (Stdio | Http); stdio — `Command`+`Arguments`+`Env`,
  http — `Url`+заголовки.
- `McpToolProvider`:
  - создаёт `McpClient` (`StdioClientTransport` / `HttpClientTransport`(SSE/Streamable));
  - `ListToolsAsync()` → набор `AIFunction` (McpClientTool);
  - `IAsyncDisposable` — корректное закрытие клиентов.

### 4. Агент и чат (`Agent/`)
- `AgentOptions`: Model, SystemPrompt, Temperature, MaxIterations(=ChatOptions),
  список skill-каталогов, список `McpServerConfig`.
- `DeepSeekAgent`:
  - держит `IChatClient`, `List<ChatMessage>` (история), `ChatOptions` (с `Tools` из
    skills + MCP).
  - `Task<string> RunAsync(string userMessage, ct)` — добавляет сообщение, вызывает
    `IChatClient`; tool-loop отрабатывает `FunctionInvokingChatClient` автоматически.
  - `IAsyncEnumerable<ChatResponseUpdate> RunStreamingAsync(...)` — стриминг токенов/вызовов
    инструментов для UI.
  - `ChatAsync(...)` — простой чат без инструментов (в т.ч. `deepseek-reasoner`).
- `AgentBuilder` — fluent-сборка: ключ, модель, skill-каталоги, MCP-серверы →
  поднимает MCP, собирает Tools, отдаёт готовый `DeepSeekAgent` (`IAsyncDisposable`).

## tests/DeepSeek.Agents.Tests (xUnit)
- **SkillLoader**: парс `SKILL.md` (frontmatter + тело) из temp-папки; `use_skill`
  возвращает инструкции нужного skill; список для системного промпта.
- **Агентский цикл**: подставной `IChatClient` (фейк, реализующий `Microsoft.Extensions.AI.IChatClient`)
  — сценарий «модель просит вызвать функцию → результат → финальный ответ»; проверка, что
  `use_skill` и инструмент вызываются и история корректна.
- **MCP**: поднять in-memory/локальный MCP-сервер из SDK (или мок `McpClient`),
  проверить, что инструменты приходят как `AIFunction` и вызываются.
- **DeepSeekClientFactory**: разбор ответа `GET /models` через подменённый `HttpMessageHandler`;
  корректная конфигурация endpoint.

## demo/DeepSeek.Agents.WinFormsDemo (net10.0-windows, максимально просто)
Одна форма:
- Поле API-ключа (по умолчанию из env), кнопка «Загрузить модели» → `ComboBox` моделей.
- Список skill-каталогов и MCP-серверов из `appsettings.json` (галочки вкл/выкл).
- Поле вывода (чат), поле ввода, кнопка «Отправить»; чекбокс «Агентский режим»
  (с инструментами) vs «Чат».
- Async-вызов `DeepSeekAgent` со стримингом в поле вывода; видны вызовы инструментов.

## Зависимости
- Библиотека:
  - `Microsoft.Extensions.AI` (IChatClient, FunctionInvokingChatClient, AIFunctionFactory)
  - `Microsoft.Extensions.AI.OpenAI` (OpenAI-совместимый клиент к DeepSeek)
  - `ModelContextProtocol` (1.4.0) — MCP-клиент + интеграция AIFunction
- Тесты: `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`.
- Демо: WinForms (`<UseWindowsForms>true</UseWindowsForms>`),
  `Microsoft.Extensions.Configuration.Json` для `appsettings.json`.

## Verification
1. `dotnet build DeepSeekMcpSkills.slnx` — сборка без ошибок.
2. `dotnet test` — все юнит-тесты зелёные (без обращений к реальному API).
3. Ручной прогон демо с реальным `DEEPSEEK_API_KEY`:
   - Загрузка списка моделей, выбор модели; обычный чат отвечает.
   - Агентский режим: тестовый MCP-сервер
     (`npx -y @modelcontextprotocol/server-everything` по stdio) + пример skill —
     модель вызывает MCP-инструмент и `use_skill`, ответ корректный.

## Открытые допущения
- Имя пакета/namespace — `DeepSeek.Agents` (можно переименовать).
- Пример skill и пример MCP-конфига кладём в демо для проверки сценария.
- Точные версии `Microsoft.Extensions.AI*` подберём при добавлении пакетов (возможны
  prerelease на момент .NET 10).
