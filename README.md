# DeepSeek.Agents

[![Made with AI](https://img.shields.io/badge/Made%20with-AI-8A2BE2?style=for-the-badge&logo=claude&logoColor=white)](https://claude.com/claude-code)

Библиотека на **.NET 10**, объединяющая модели **DeepSeek** и **YandexGPT** (Yandex AI Studio),
навыки в стиле **Claude (SKILL.md)**, базу знаний (RAG как инструмент), подключение **MCP-серверов**
и **агентский цикл вызова инструментов** за одним текучим API. В комплекте — устойчивость к сбоям
(повторы/Polly/авто-reconnect MCP), интеграция с DI для ASP.NET Core, набор тестов и минимальное
демо на WinForms.

---

## Содержание

- [Возможности](#возможности)
- [Архитектура и фундамент](#архитектура-и-фундамент)
- [Структура решения](#структура-решения)
- [Требования и установка](#требования-и-установка)
- [Быстрый старт](#быстрый-старт)
- [Провайдеры: DeepSeek и YandexGPT](#провайдеры-deepseek-и-yandexgpt)
- [Список моделей и выбор модели](#список-моделей-и-выбор-модели)
- [Обычный чат и режим агента](#обычный-чат-и-режим-агента)
- [Навыки (Skills)](#навыки-skills)
- [MCP-серверы](#mcp-серверы)
- [База знаний (RAG как инструмент)](#база-знаний-rag-как-инструмент)
- [Устойчивость к сбоям](#устойчивость-к-сбоям)
- [ASP.NET Core / Dependency Injection](#aspnet-core--dependency-injection)
- [Справочник API](#справочник-api)
- [Демо на WinForms](#демо-на-winforms)
- [Сборка, тесты, запуск](#сборка-тесты-запуск)
- [Частые вопросы](#частые-вопросы)

---

## Возможности

| Требование | Где реализовано |
|---|---|
| Провайдеры DeepSeek и YandexGPT | `AiProviderOptions` / `DeepSeekOptions` / `YandexGptOptions` |
| Получение списка моделей | `AiClientFactory.ListModelsAsync` |
| Использование skills при запросах | `Skills/` (`SKILL.md` + инструмент `use_skill`) |
| Использование MCP-серверов | `Mcp/` (stdio + HTTP/SSE, авто-reconnect) |
| База знаний (RAG как инструмент) | `Knowledge/` (`IKnowledgeSearch` → `search_knowledge_base`) |
| Агентская работа и чат | `DeepSeekAgent`, `AgentBuilder` |
| Запуск с выбранной моделью | `WithModel(...)` / `DefaultModel` |
| Тесты | `tests/` (52 теста, офлайн + опциональные live) |
| Демо | `demo/` (WinForms, переключение провайдера) |

---

## Архитектура и фундамент

Библиотека построена на стандартной экосистеме .NET AI, а не «с нуля»:

- **Доступ к провайдерам** — `Microsoft.Extensions.AI.OpenAI`: официальный клиент OpenAI
  направляется на OpenAI-совместимый эндпоинт провайдера (DeepSeek или YandexGPT) и отдаётся как
  `IChatClient`. Провайдер выбирается через `AiProviderOptions` (`DeepSeekOptions` / `YandexGptOptions`);
  авторизацию и заголовки провайдера ставит `ProviderAuthHandler`.
- **Цикл вызова инструментов** — `Microsoft.Extensions.AI` `FunctionInvokingChatClient`: цикл
  «модель просит инструмент → выполнить → вернуть результат → продолжить» работает автоматически.
- **MCP** — официальный SDK `ModelContextProtocol` (stdio + Streamable HTTP/SSE). Инструменты MCP
  уже реализуют `AIFunction`, поэтому попадают прямо в `ChatOptions.Tools`.
- **Навыки** — собственная реализация (готового пакета под .NET нет): загрузчик `SKILL.md` плюс
  инструмент `use_skill` либо режим «всегда активных» навыков.

> DeepSeek совместим с OpenAI Chat Completions. Tool-calling поддерживает `deepseek-chat`;
> `deepseek-reasoner` лучше использовать для обычного чата (он возвращает рассуждения и хуже
> работает с функциями).

---

## Структура решения

```
DeepSeekMcpSkills.slnx
├─ src/DeepSeek.Agents/                — библиотека
│  ├─ DeepSeek/    — провайдеры (DeepSeek/YandexGPT): опции, AiClientFactory, ProviderAuthHandler
│  ├─ Skills/      — навыки SKILL.md, реестр, инструмент use_skill
│  ├─ Mcp/         — подключение MCP, прокси-инструменты, авто-reconnect
│  ├─ Knowledge/   — база знаний: IKnowledgeSearch, инструмент search_knowledge_base
│  ├─ Agent/       — DeepSeekAgent, AgentBuilder, режимы навыков
│  └─ DependencyInjection/ — регистрация в DI, фабрика агентов
├─ tests/DeepSeek.Agents.Tests/        — xUnit (офлайн + опциональные live-тесты)
└─ demo/DeepSeek.Agents.WinFormsDemo/  — минимальное приложение-чат
```

Корневой namespace — `DeepSeek.Agents`.

---

## Требования и установка

- **.NET SDK 10**
- **API-ключ провайдера** — задаётся в коде/конфиге или через переменные окружения:
  - DeepSeek — `DEEPSEEK_API_KEY` (поддерживается и `DEEPSEEK_KEY`);
  - YandexGPT — `YANDEX_API_KEY` (или `YANDEXGPT_API_KEY`) + `YANDEX_FOLDER_ID`.
- Для локальных stdio-серверов MCP — **Node.js / `npx`** в PATH.

Задать ключ в окружении:

```powershell
setx DEEPSEEK_API_KEY "sk-..."
# либо для YandexGPT:
setx YANDEX_API_KEY "AQVN..."; setx YANDEX_FOLDER_ID "b1g..."
```

Подключение как проект:

```xml
<ProjectReference Include="..\src\DeepSeek.Agents\DeepSeek.Agents.csproj" />
```

---

## Быстрый старт

Автономное использование через `AgentBuilder` (без DI):

```csharp
using DeepSeek.Agents;

await using var agent = await new AgentBuilder()
    .WithApiKey(Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY")!) // или опустить — возьмётся из env
    .WithModel("deepseek-chat")
    .WithSystemPrompt("Ты полезный ассистент.")
    .BuildAsync();

string reply = await agent.RunAsync("Привет! Что такое MCP?");
Console.WriteLine(reply);
```

Со стримингом ответа:

```csharp
await foreach (var update in agent.RunStreamingAsync("Кратко объясни async/await."))
    Console.Write(update.Text);
```

С навыками и MCP-сервером:

```csharp
await using var agent = await new AgentBuilder()
    .WithModel("deepseek-chat")
    .AddSkillDirectory("skills")                       // папки с файлами SKILL.md
    .WithSkillMode(SkillMode.Active)                   // навыки применяются всегда
    .AddMcpServer(new McpServerConfig                  // локальный MCP-сервер по stdio
    {
        Name = "everything",
        TransportKind = McpTransportKind.Stdio,
        Command = "npx",
        Arguments = ["-y", "@modelcontextprotocol/server-everything"],
    })
    .WithMcpResilience(new McpResilienceOptions { MaxRetries = 2 })
    .BuildAsync();

string answer = await agent.RunAsync("Покажи доступные инструменты и вызови один из них.");
```

---

## Провайдеры: DeepSeek и YandexGPT

Оба провайдера — OpenAI-совместимые, поэтому используется один и тот же `IChatClient`. Различаются
только эндпоинт, схема авторизации и формат имени модели:

| | DeepSeek | YandexGPT (Yandex AI Studio) |
|---|---|---|
| Base URL | `https://api.deepseek.com` | `https://llm.api.cloud.yandex.net` |
| Авторизация | `Authorization: Bearer <key>` | `Authorization: Api-Key <key>` + заголовок `x-folder-id` |
| Модель | `deepseek-chat` | `gpt://<folder_id>/yandexgpt/latest` |
| Env-переменные | `DEEPSEEK_API_KEY` / `DEEPSEEK_KEY` | `YANDEX_API_KEY` / `YANDEXGPT_API_KEY`, `YANDEX_FOLDER_ID` |

> Авторизацию и `x-folder-id` для чата выставляет `ProviderAuthHandler` — он перекрывает заголовок,
> который по умолчанию ставит OpenAI SDK (иначе YandexGPT отвечал бы `401`).

> 🔒 **Персональные данные (РФ).** Для заявок с паспортными/персональными данными используйте
> **YandexGPT** (обработка в РФ, 152-ФЗ), а не прямой API DeepSeek (серверы в Китае → трансграничная
> передача). Подробности и сравнение — в [docs/provider-choice.md](docs/provider-choice.md).

### Автономно (`AgentBuilder`)

```csharp
// DeepSeek
await using var agent = await new AgentBuilder()
    .UseDeepSeek(apiKey)                     // или ключ из DEEPSEEK_API_KEY
    .BuildAsync();

// YandexGPT
await using var agent = await new AgentBuilder()
    .UseYandexGpt(apiKey, folderId)          // модель по умолчанию gpt://<folder>/yandexgpt/latest
    .BuildAsync();

// либо явно, любым набором параметров провайдера:
new AgentBuilder().WithProvider(new YandexGptOptions { ApiKey = key, FolderId = folderId })
                  .WithModel("gpt://<folder>/yandexgpt-lite/latest");
```

### В DI (ASP.NET Core)

```csharp
builder.Services.AddDeepSeekAgents(o =>
{
    o.Provider = AiProviderKind.YandexGpt;   // по умолчанию AiProviderKind.DeepSeek
    o.FolderId = "b1g...";                    // только для YandexGPT
    // o.ApiKey не указан -> возьмётся из YANDEX_API_KEY / YANDEXGPT_API_KEY
});
```

Или через `appsettings.json` (секция биндится в `DeepSeekAgentsOptions`):

```jsonc
{
  "DeepSeek": {
    "Provider": "YandexGpt",
    "FolderId": "b1g...",
    "DefaultModel": "gpt://b1g.../yandexgpt/latest"
  }
}
```

## Список моделей и выбор модели

```csharp
// AiClientFactory работает для любого провайдера (DeepSeek/YandexGPT):
var factory = new AiClientFactory(new DeepSeekOptions { ApiKey = key });

foreach (var model in await factory.ListModelsAsync())
    Console.WriteLine(model.Id);   // deepseek-chat, deepseek-reasoner, ...
```

У YandexGPT нет эндпоинта `/models` — `ListModelsAsync` вернёт стандартный список
(`gpt://<folder>/yandexgpt/latest`, `…/yandexgpt-lite/latest`) по `FolderId`.

Модель агента задаётся через `AgentBuilder.WithModel("...")`, в DI — через `DefaultModel`
или параметр `CreateAgentAsync(model: "...")`.

---

## Обычный чат и режим агента

`DeepSeekAgent.ToolsEnabled` переключает использование инструментов:

```csharp
agent.ToolsEnabled = true;   // агентский режим: навыки + MCP-инструменты
agent.ToolsEnabled = false;  // чистый чат (например, для deepseek-reasoner)
```

Дополнительно:

```csharp
agent.Reset();                 // очистить историю, сохранив системный промпт
var history = agent.History;   // прочитать историю разговора
```

---

## Навыки (Skills)

Навык — это папка с файлом `SKILL.md`: YAML-фронтматтер (метаданные) плюс инструкции в markdown.

```markdown
---
name: pirate-speak
description: Переписывать ответ в пиратском стиле.
version: "1.0"
---

# Пиратский стиль
Переписывай финальный ответ в пиратском стиле: начинай с «Ahoy», заканчивай «⚓».
```

Два режима применения (`AgentBuilder.WithSkillMode` / `DeepSeekAgentsOptions.SkillMode`):

- **`Discoverable`** (по умолчанию) — модель видит только имя + описание и подгружает полные
  инструкции по требованию через инструмент `use_skill`. Подходит для большого каталога.
  ⚠️ Навык срабатывает, только если запрос «совпадает» с ним, поэтому чисто *стилевой* навык
  (например, «отвечай как пират») не активируется на постороннем фактическом вопросе.
- **`Active`** — полные инструкции всех навыков кладутся в системный промпт и применяются к
  **каждому** ответу. Подходит, когда пользователь явно закрепил несколько навыков (стиль и т.п.).

```csharp
new AgentBuilder()
    .AddSkillDirectory("skills")
    .WithSkillMode(SkillMode.Active);
```

---

## MCP-серверы

Подключение локальных (stdio) и удалённых (HTTP/SSE) MCP-серверов через `McpServerConfig`:

```csharp
// Локальный сервер (дочерний процесс, stdio)
new McpServerConfig
{
    Name = "everything",
    TransportKind = McpTransportKind.Stdio,
    Command = "npx",
    Arguments = ["-y", "@modelcontextprotocol/server-everything"],
    Environment = new() { ["MY_VAR"] = "value" },   // опционально
};

// Удалённый сервер (Streamable HTTP / SSE)
new McpServerConfig
{
    Name = "microsoft-learn",
    TransportKind = McpTransportKind.Http,
    Url = "https://learn.microsoft.com/api/mcp",
    Headers = new() { ["Authorization"] = "Bearer ..." },  // опционально
};
```

Инструменты всех серверов автоматически становятся доступны модели. Имена не конфликтуют между
серверами благодаря префиксации именем сервера на стороне SDK.

---

## База знаний (RAG как инструмент)

База знаний подключается как инструмент `search_knowledge_base`: модель сама вызывает поиск,
получает релевантные документы и формирует ответ на их основе (со ссылкой на источник). Это
встаёт в тот же агентский цикл, что скиллы и MCP.

Реализуйте интерфейс `IKnowledgeSearch` под свой бэкенд (Manticore, Postgres FTS/pgvector и т.п.):

```csharp
public interface IKnowledgeSearch
{
    Task<IReadOnlyList<KnowledgeDocument>> SearchAsync(KnowledgeQuery query, CancellationToken ct = default);
}
```

Подключение — автономно или через DI:

```csharp
// Автономно
new AgentBuilder().WithKnowledgeBase(myKnowledgeSearch);

// DI — просто зарегистрируйте свою реализацию, фабрика подхватит её автоматически
builder.Services.AddSingleton<IKnowledgeSearch, ManticoreKnowledgeSearch>();
builder.Services.AddDeepSeekAgents(o => { /* ... */ });
```

Для старта/тестов есть `InMemoryKnowledgeSearch` (поиск по совпадению слов):

```csharp
var kb = new InMemoryKnowledgeSearch(
[
    new KnowledgeDocument
    {
        Id = "kb/levels/platinum",
        Title = "Уровень Платинум",
        Content = "Платинум — высший уровень. Условия: оборот от 1 000 000 ₽/год, " +
                  "бесплатная доставка, персональный менеджер, поддержка 24/7.",
        Source = "kb/levels/platinum",
    },
]);

await using var agent = await new AgentBuilder().WithKnowledgeBase(kb).BuildAsync();
await agent.RunAsync("Что такое уровень Платинум?");
// модель вызовет search_knowledge_base и ответит по найденной статье
```

### Пример адаптера к Manticore (полнотекст)

```csharp
public sealed class ManticoreKnowledgeSearch(NpgsqlDataSource db) : IKnowledgeSearch
{
    public async Task<IReadOnlyList<KnowledgeDocument>> SearchAsync(KnowledgeQuery query, CancellationToken ct = default)
    {
        // Manticore говорит по протоколу MySQL/HTTP; здесь — псевдокод запроса:
        // SELECT id, title, content, source, WEIGHT() AS w
        // FROM kb WHERE MATCH(@q) ORDER BY w DESC LIMIT @k
        // ... выполнить и спроецировать в KnowledgeDocument ...
        return [];
    }
}
```

> **Важно:** у DeepSeek нет эндпоинта эмбеддингов. Начните с **полнотекстового** поиска (Manticore
> `MATCH` / Postgres FTS) — для запросов вроде «уровень Платинум» этого достаточно. **Векторный**
> (семантический) поиск добавите позже, подключив отдельный провайдер эмбеддингов.

Настройки инструмента (имя, описание, `TopK`, обрезка, подсказка в промпт) — через
`KnowledgeToolOptions` (передаётся в `WithKnowledgeBase(...)` или регистрируется в DI).

---

## Устойчивость к сбоям

Реализована на трёх уровнях:

| Слой | Механизм |
|---|---|
| Чат (OpenAI) | встроенный повтор SDK (`MaxRetries`) либо Polly в DI |
| `GET /models` | собственный повтор с экспоненциальным бэкоффом либо Polly в DI |
| Вызовы MCP-инструментов | повтор **+ авто-reconnect** при обрывах соединения |

### HTTP-вызовы (чат и список моделей)

```csharp
new DeepSeekOptions
{
    ApiKey = key,
    MaxRetries = 3,                          // повторы на 408/429/5xx и сетевых ошибках
    NetworkTimeout = TimeSpan.FromSeconds(60),
};
```

В DI по умолчанию включён стандартный конвейер **Polly**
(`Microsoft.Extensions.Http.Resilience`: повторы + предохранитель + таймауты + ограничитель
скорости) — см. раздел про DI.

### Вызовы MCP-инструментов и авто-reconnect

Каждый MCP-инструмент — стабильный прокси поверх самовосстанавливающегося соединения. При сбое
уровня соединения (упал stdio-процесс, оборвался транспорт) соединение **закрывает мёртвую
сессию, переподключается** (заново запускает процесс / пересоздаёт HTTP-сессию) и повторяет вызов.

> Безопасно для неидемпотентных инструментов: повтор/reconnect срабатывает **только** на сбоях
> соединения (запрос гарантированно не дошёл), но **не** на ошибках самого инструмента и **не** на
> таймаутах вызова, где инструмент мог уже выполниться.

```csharp
new AgentBuilder().WithMcpResilience(new McpResilienceOptions
{
    MaxRetries = 2,
    BaseDelay = TimeSpan.FromMilliseconds(250),
});
```

### Логирование

Повторы HTTP и переподключения MCP пишутся в журнал через `ILogger` (по умолчанию отключён).

- **DI** — если в контейнере зарегистрирован `ILoggerFactory` (а в ASP.NET Core он есть всегда),
  он подхватывается автоматически: ничего настраивать не нужно.
- **Автономно** — передайте фабрику логгеров в построитель:

```csharp
new AgentBuilder().WithLoggerFactory(loggerFactory);
```

Внутренний журнал MCP-клиента (JSON-RPC/транспорт) также включается этим `ILoggerFactory`.

---

## ASP.NET Core / Dependency Injection

Регистрация один раз при старте; затем внедряется `IDeepSeekAgentFactory`, и на каждый разговор
создаётся отдельный агент. Клиент чата, навыки и MCP-подключения — **общие singleton'ы**
(MCP-серверы поднимаются один раз, лениво); агент владеет только своей историей.

### Регистрация

```csharp
// Program.cs
builder.Services.AddDeepSeekAgents(builder.Configuration.GetSection("DeepSeek"));

// либо в коде:
builder.Services.AddDeepSeekAgents(o =>
{
    o.DefaultModel = "deepseek-chat";
    o.SystemPrompt = "Ты полезный ассистент.";
    o.SkillDirectories = ["skills"];
    o.SkillMode = SkillMode.Active;
    o.UseStandardResilience = true;          // Polly (по умолчанию)
    o.NetworkTimeout = TimeSpan.FromSeconds(60);
});
```

### Конфигурация (appsettings.json)

```jsonc
{
  "DeepSeek": {
    // ApiKey можно не указывать -> возьмётся из DEEPSEEK_API_KEY / DEEPSEEK_KEY
    "DefaultModel": "deepseek-chat",
    "SystemPrompt": "Ты полезный ассистент.",
    "SkillDirectories": [ "skills" ],
    "SkillMode": "Active",
    "UseStandardResilience": true,
    "McpMaxRetries": 2,
    "McpServers": [
      {
        "Name": "everything",
        "TransportKind": "Stdio",
        "Command": "npx",
        "Arguments": [ "-y", "@modelcontextprotocol/server-everything" ]
      },
      {
        "Name": "microsoft-learn",
        "TransportKind": "Http",
        "Url": "https://learn.microsoft.com/api/mcp"
      }
    ]
  }
}
```

### Minimal API endpoint

```csharp
app.MapPost("/chat", async (ChatRequest req, IDeepSeekAgentFactory agents) =>
{
    await using var agent = await agents.CreateAgentAsync();   // новый разговор на запрос
    return Results.Ok(new { reply = await agent.RunAsync(req.Message) });
});

record ChatRequest(string Message);
```

### Контроллер с сохранением разговора

Агент хранит историю, поэтому для многошагового диалога держите его (например, в кэше по id сессии),
а не создавайте на каждый запрос:

```csharp
[ApiController]
[Route("api/chat")]
public sealed class ChatController(IDeepSeekAgentFactory agents, IMemoryCache cache) : ControllerBase
{
    [HttpPost("{sessionId}")]
    public async Task<IActionResult> Post(string sessionId, [FromBody] ChatRequest req)
    {
        var agent = await cache.GetOrCreateAsync(sessionId, async _ =>
            await agents.CreateAgentAsync());

        var reply = await agent!.RunAsync(req.Message);
        return Ok(new { reply });
    }
}
```

> Не забывайте освобождать агента (`await agent.DisposeAsync()`) при выселении из кэша.

### Зарегистрированные сервисы

| Сервис | Назначение |
|---|---|
| `IDeepSeekAgentFactory` | создание агентов на разговор |
| `IChatClient` | готовый function-invoking клиент для модели по умолчанию (простой чат) |
| `AiClientFactory` | создание клиентов чата, список моделей (любой провайдер) |
| `AiProviderOptions` | опции выбранного провайдера (`DeepSeekOptions`/`YandexGptOptions`) |
| `DeepSeekClientFactory` | back-compat адаптер над `AiClientFactory` |
| `SkillRegistry` | загруженные навыки |
| `DeepSeekAgentsOptions` | эффективные настройки |
| `IHttpClientFactory` | при включённом Polly — named-клиент `"AiAgent"` |

### Тонкая настройка Polly

```csharp
builder.Services.AddDeepSeekAgents(o => { /* ... */ });
builder.Services.AddHttpClient("AiAgent")
    .AddStandardResilienceHandler(o => o.Retry.MaxRetryAttempts = 5);
```

---

## Справочник API

### `AgentBuilder`

| Метод | Описание |
|---|---|
| `UseDeepSeek(apiKey?)` | провайдер DeepSeek |
| `UseYandexGpt(apiKey?, folderId?)` | провайдер YandexGPT |
| `WithProvider(AiProviderOptions)` | произвольный провайдер |
| `WithApiKey(string)` | API-ключ (иначе из окружения) |
| `WithBaseUrl(string)` | базовый URL API |
| `WithModel(string)` | модель |
| `WithSystemPrompt(string)` | системный промпт |
| `WithTemperature(float)` | температура |
| `AddSkillDirectory(string)` | каталог с `SKILL.md` |
| `WithSkillMode(SkillMode)` | режим навыков |
| `AddMcpServer(McpServerConfig)` | MCP-сервер |
| `WithMcpResilience(McpResilienceOptions)` | политика повторов/reconnect MCP |
| `WithKnowledgeBase(IKnowledgeSearch, KnowledgeToolOptions?)` | база знаний как инструмент |
| `WithLoggerFactory(ILoggerFactory)` | логирование повторов/переподключений |
| `BuildAsync(ct)` | собрать `DeepSeekAgent` |

### `DeepSeekAgent`

| Член | Описание |
|---|---|
| `RunAsync(message, ct)` | отправить сообщение, вернуть финальный текст |
| `RunStreamingAsync(message, ct)` | стрим `ChatResponseUpdate` |
| `ToolsEnabled` | вкл/выкл инструменты |
| `History` | история разговора |
| `Reset()` | очистить историю (системный промпт сохраняется) |
| `DisposeAsync()` | освободить ресурсы (если владеет ими) |

### `AiClientFactory` (и back-compat `DeepSeekClientFactory`)

| Член | Описание |
|---|---|
| `CreateChatClient(model)` | `IChatClient` для модели (любой провайдер) |
| `ListModelsAsync(ct)` | список моделей (`GET /models` или стандартный список у YandexGPT) |

### Опции провайдера / `DeepSeekAgentsOptions`

- `AiProviderOptions` (база) → `DeepSeekOptions`, `YandexGptOptions` (`FolderId`).
  Общие поля: `ApiKey`, `BaseUrl`, `MaxRetries`, `NetworkTimeout`.
- `DeepSeekAgentsOptions` (для DI): `Provider` (`AiProviderKind`), `FolderId`, `DefaultModel`,
  `SystemPrompt`, `Temperature`, `SkillDirectories`, `SkillMode`, `McpServers`,
  `UseStandardResilience`, `MaxRetries`, `NetworkTimeout`, `McpMaxRetries`, `McpRetryBaseDelay`.

---

## Демо на WinForms

`demo/DeepSeek.Agents.WinFormsDemo` — намеренно простое приложение:

- поле API-ключа (по умолчанию из окружения) и кнопка «Load models» → список моделей;
- списки навыков и MCP-серверов из `appsettings.json` (галочки вкл/выкл);
- поле вывода со стримингом, поле ввода, кнопки «Send» и «Cancel» (отмена текущей генерации);
- переключатели «Agent mode», «Apply skills always (active)» и «Knowledge base».

Демо включает пример **базы знаний** (`InMemoryKnowledgeSearch` на документах из `appsettings.json`:
уровни лояльности, возврат товара). Спросите «Что такое уровень Платинум?» — модель вызовет
`search_knowledge_base` и ответит по статье со ссылкой на источник.

Пример навыка лежит в `demo/.../skills/pirate-speak/SKILL.md`.

```bash
dotnet run --project demo/DeepSeek.Agents.WinFormsDemo
```

---

## Сборка, тесты, запуск

```bash
dotnet build DeepSeekMcpSkills.slnx
dotnet test  DeepSeekMcpSkills.slnx        # офлайн-тесты; live-тесты идут только при наличии ключа
dotnet run --project demo/DeepSeek.Agents.WinFormsDemo
```

Тесты в `LiveApiTests` обращаются к реальному API и реальному MCP-серверу, когда доступны ключ
(и `npx`), и ничего не делают в противном случае — поэтому `dotnet test` остаётся «зелёным» офлайн.

---

## Частые вопросы

**Навык включён, но не применяется.** Скорее всего активен режим `Discoverable`, а навык —
стилевой. Включите `SkillMode.Active` (или галочку «Apply skills always» в демо).

**Где взять ключ.** DeepSeek — личный кабинет → API keys (`DEEPSEEK_API_KEY` / `DEEPSEEK_KEY`).
YandexGPT — сервисный аккаунт Yandex Cloud с ролью `ai.languageModels.user` → API-ключ
(`YANDEX_API_KEY`) и идентификатор каталога (`YANDEX_FOLDER_ID`).

**DeepSeek или YandexGPT.** Оба работают через один `IChatClient`. Провайдер выбирается
`AgentBuilder.UseDeepSeek()/UseYandexGpt()` или `DeepSeekAgentsOptions.Provider` в DI. Для YandexGPT
обязателен `FolderId`, а модель задаётся как `gpt://<folder>/yandexgpt/latest`.

**Файл решения — `.slnx`, а не `.sln`.** Это новый XML-формат решения; команды `dotnet`
работают с ним напрямую.

**Можно ли без MCP/навыков.** Да: не добавляйте каталоги навыков и MCP-серверы — получится
обычный чат с выбранной моделью.

**Несколько навыков одновременно.** Да. В режиме `Active` инструкции всех загруженных навыков
попадают в системный промпт сразу. В режиме `Discoverable` модель может вызвать `use_skill`
несколько раз за разговор. В демо можно отметить сразу несколько папок навыков.

**Переподключение MCP.** Для stdio упавший процесс перезапускается автоматически при следующем
вызове инструмента; для HTTP сессия пересоздаётся. Управляется `McpResilienceOptions` /
`McpMaxRetries`.
