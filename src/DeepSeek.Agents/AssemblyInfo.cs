using System.Runtime.CompilerServices;

// Открываем internal-типы тестовому проекту (фабрика, транспорты, соединения MCP и т.п.).
[assembly: InternalsVisibleTo("DeepSeek.Agents.Tests")]
