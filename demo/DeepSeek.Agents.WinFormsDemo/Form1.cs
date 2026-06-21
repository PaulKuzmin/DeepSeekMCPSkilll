using DeepSeek.Agents;
using Microsoft.Extensions.AI;

namespace DeepSeek.Agents.WinFormsDemo;

/// <summary>
/// Намеренно минимальный UI поверх библиотеки DeepSeek.Agents: выбрать модель, отметить навыки
/// и MCP-серверы и общаться — в обычном режиме или в режиме агента (с инструментами).
/// </summary>
public sealed class Form1 : Form
{
    private readonly DemoConfig _config = DemoConfig.Load();

    private readonly TextBox _apiKey = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };
    private readonly Button _loadModels = new() { Text = "Load models", AutoSize = true };
    private readonly ComboBox _model = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
    private readonly CheckedListBox _skills = new() { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
    private readonly CheckedListBox _mcp = new() { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
    private readonly CheckBox _agentMode = new() { Text = "Agent mode (use skills + MCP tools)", AutoSize = true, Checked = true };
    private readonly CheckBox _activeSkills = new() { Text = "Apply skills always (active)", AutoSize = true, Checked = true };
    private readonly CheckBox _useKnowledge = new() { Text = "Knowledge base", AutoSize = true, Checked = true };
    private readonly Button _newChat = new() { Text = "New chat", AutoSize = true };
    private readonly TextBox _output = new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        Font = new Font("Consolas", 9.5f),
    };
    private readonly TextBox _input = new() { Dock = DockStyle.Fill, Multiline = true };
    private readonly Button _send = new() { Text = "Send", Dock = DockStyle.Fill };
    private readonly Button _cancel = new() { Text = "Cancel", AutoSize = true, Enabled = false };

    private DeepSeekAgent? _agent;
    private CancellationTokenSource? _cts;   // отмена текущей генерации

    public Form1()
    {
        Text = "DeepSeek Agents — Demo";
        Width = 920;
        Height = 680;
        StartPosition = FormStartPosition.CenterScreen;

        BuildLayout();
        PopulateConfigLists();

        _apiKey.Text = DeepSeekOptions.ResolveApiKeyFromEnvironment() ?? "";
        _model.Items.AddRange(["deepseek-chat", "deepseek-reasoner"]);
        _model.SelectedIndex = 0;

        _loadModels.Click += async (_, _) => await LoadModelsAsync();
        _send.Click += async (_, _) => await SendAsync();
        _cancel.Click += (_, _) => _cts?.Cancel();
        _newChat.Click += (_, _) => ResetSession();

        // Любое изменение конфигурации сессии сбрасывает текущего агента — он пересоздастся.
        _model.SelectedIndexChanged += (_, _) => InvalidateAgent();
        _model.TextChanged += (_, _) => InvalidateAgent();
        _skills.ItemCheck += (_, _) => BeginInvoke(InvalidateAgent);
        _mcp.ItemCheck += (_, _) => BeginInvoke(InvalidateAgent);
        _agentMode.CheckedChanged += (_, _) => { if (_agent is not null) _agent.ToolsEnabled = _agentMode.Checked; };
        _activeSkills.CheckedChanged += (_, _) => InvalidateAgent();
        _useKnowledge.CheckedChanged += (_, _) => InvalidateAgent();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));

        // Строка 0: API-ключ + модель.
        var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, AutoSize = true };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        top.Controls.Add(new Label { Text = "API key:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 3, 3) }, 0, 0);
        top.Controls.Add(_apiKey, 1, 0);
        top.Controls.Add(_loadModels, 2, 0);
        top.Controls.Add(new Label { Text = "Model:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(12, 8, 3, 3) }, 3, 0);
        top.Controls.Add(_model, 4, 0);

        // Строка 1: навыки и MCP рядом.
        var lists = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        lists.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        lists.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        lists.Controls.Add(new Label { Text = "Skills", AutoSize = true }, 0, 0);
        lists.Controls.Add(new Label { Text = "MCP servers", AutoSize = true }, 1, 0);
        lists.Controls.Add(_skills, 0, 1);
        lists.Controls.Add(_mcp, 1, 1);

        // Строка 3: ввод + элементы управления.
        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bottom.Controls.Add(_input, 0, 0);
        bottom.Controls.Add(_send, 1, 0);
        var flags = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        flags.Controls.Add(_agentMode);
        flags.Controls.Add(_activeSkills);
        flags.Controls.Add(_useKnowledge);
        flags.Controls.Add(_cancel);
        flags.Controls.Add(_newChat);
        bottom.Controls.Add(flags, 0, 1);
        bottom.SetColumnSpan(flags, 2);

        root.Controls.Add(top, 0, 0);
        root.Controls.Add(lists, 0, 1);
        root.Controls.Add(_output, 0, 2);
        root.Controls.Add(bottom, 0, 3);
        Controls.Add(root);
    }

    private void PopulateConfigLists()
    {
        foreach (var dir in _config.SkillDirectories)
            _skills.Items.Add(dir, isChecked: true);
        foreach (var server in _config.McpServers)
            _mcp.Items.Add(server, isChecked: false);
    }

    private async Task LoadModelsAsync()
    {
        try
        {
            SetBusy(true);
            var factory = new DeepSeekClientFactory(new DeepSeekOptions { ApiKey = NullIfEmpty(_apiKey.Text) });
            var models = await factory.ListModelsAsync();

            var selected = _model.Text;
            _model.Items.Clear();
            foreach (var model in models)
                _model.Items.Add(model.Id);
            _model.Text = _model.Items.Contains(selected)
                ? selected
                : (_model.Items.Count > 0 ? _model.Items[0]!.ToString() : "");
            AppendLine($"[info] Loaded {models.Count} model(s).");
        }
        catch (Exception ex)
        {
            AppendLine($"[error] Could not load models: {ex.Message}");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task SendAsync()
    {
        var prompt = _input.Text.Trim();
        if (prompt.Length == 0)
            return;

        _cts = new CancellationTokenSource();
        try
        {
            SetBusy(true);
            await EnsureAgentAsync(_cts.Token);
            _agent!.ToolsEnabled = _agentMode.Checked;

            _input.Clear();
            AppendLine($"You: {prompt}");
            Append("Assistant: ");

            await foreach (var update in _agent.RunStreamingAsync(prompt, _cts.Token))
            {
                foreach (var content in update.Contents)
                {
                    switch (content)
                    {
                        case FunctionCallContent call:
                            Append($"\n  [tool → {call.Name}]");
                            break;
                        case FunctionResultContent:
                            Append("\n  [tool result received]\n");
                            break;
                    }
                }
                if (!string.IsNullOrEmpty(update.Text))
                    Append(update.Text);
            }
            AppendLine("");
        }
        catch (OperationCanceledException)
        {
            AppendLine("\n[cancelled]");
        }
        catch (Exception ex)
        {
            AppendLine($"\n[error] {ex.Message}");
        }
        finally
        {
            SetBusy(false);
            _cts.Dispose();
            _cts = null;
        }
    }

    private async Task EnsureAgentAsync(CancellationToken cancellationToken)
    {
        if (_agent is not null)
            return;

        var builder = new AgentBuilder()
            .WithApiKey(_apiKey.Text)
            .WithModel(string.IsNullOrWhiteSpace(_model.Text) ? "deepseek-chat" : _model.Text)
            .WithSystemPrompt("You are a helpful assistant. Use available skills and tools when relevant.")
            .WithSkillMode(_activeSkills.Checked ? SkillMode.Active : SkillMode.Discoverable);

        foreach (var index in _skills.CheckedIndices.Cast<int>())
        {
            var dir = _config.SkillDirectories[index];
            builder.AddSkillDirectory(DemoConfig.ResolveSkillDirectory(dir));
        }

        foreach (var index in _mcp.CheckedIndices.Cast<int>())
            builder.AddMcpServer(_config.McpServers[index].ToConfig());

        // База знаний: документы из appsettings.json → инструмент search_knowledge_base.
        if (_useKnowledge.Checked && _config.Knowledge.Count > 0)
        {
            var documents = _config.Knowledge.Select(k => k.ToDocument());
            builder.WithKnowledgeBase(new InMemoryKnowledgeSearch(documents));
        }

        _agent = await builder.BuildAsync(cancellationToken);
        AppendLine("[info] Session started.");
    }

    private void InvalidateAgent()
    {
        if (_agent is null)
            return;
        var stale = _agent;
        _agent = null;
        _ = stale.DisposeAsync();
        AppendLine("[info] Configuration changed — session will restart on next message.");
    }

    private void ResetSession()
    {
        InvalidateAgent();
        _output.Clear();
    }

    private void SetBusy(bool busy)
    {
        _send.Enabled = !busy;
        _loadModels.Enabled = !busy;
        _cancel.Enabled = busy;        // отмена доступна только во время генерации
        UseWaitCursor = busy;
    }

    private void Append(string text) => _output.AppendText(text);
    private void AppendLine(string text) => _output.AppendText(text + Environment.NewLine);

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _ = _agent?.DisposeAsync();
        base.OnFormClosing(e);
    }
}
