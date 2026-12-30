using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LiveEditorApp;

public sealed class ItemRow
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string InternalName { get; init; } = "";
    public int MaxAmount { get; init; }
    public bool CanBeSpawned { get; init; }
    public bool CanBePlated { get; init; }
    public string Type { get; init; } = "";
    public string SpawnableText => CanBeSpawned ? "是" : "受限";
    public string PlatableText => CanBePlated ? "是" : "";
}

public sealed class CmdRow
{
    public string Name { get; init; } = "";
    public string Args { get; init; } = "";
    public bool Hidden { get; init; }
    public string ArgsText => Args switch { "none" => "无", "string" => "字符串", _ => Args };
    public string HiddenText => Hidden ? "隐藏" : "";
}

public sealed class StatRow
{
    public string Name { get; init; } = "";
    public float Current { get; init; }
    public float Max { get; init; }
    public float Min { get; init; }
    public float Regen { get; init; }
    public float Fade { get; init; }
    public bool Writable { get; init; } = true;

    /// <summary>Health only: the ceiling natural regeneration heals up to.</summary>
    public float? TargetHealth { get; init; }

    /// <summary>Cheap text bar so fill level is readable at a glance.</summary>
    public string Bar
    {
        get
        {
            if (Max <= Min) return "";
            var pct = Math.Clamp((Current - Min) / (Max - Min), 0f, 1f);
            var filled = (int)Math.Round(pct * 20);
            return new string('█', filled) + new string('·', 20 - filled) + $"  {pct * 100:0}%";
        }
    }

    /// <summary>Why a stat may not stay where you put it.</summary>
    public string Notes
    {
        get
        {
            var parts = new List<string>();
            if (!Writable) parts.Add("只读");
            if (TargetHealth is { } t) parts.Add($"恢复上限 {t:0.#}");
            if (Regen > 0) parts.Add($"恢复 {Regen:0.##}/秒");
            if (Fade > 0) parts.Add($"衰减 {Fade:0.##}/秒");
            return string.Join("  ·  ", parts);
        }
    }
}

public partial class MainWindow : Window
{
    // Located on first use; the port/token are read from UserData\LiveEditor.port
    // beneath it. Cached because the answer cannot change while the app is running.
    private string? _gameDir;

    private readonly LiveEditorClient _client = new();
    private readonly List<ItemRow> _allItems = new();
    private readonly List<CmdRow> _allCommands = new();

    public MainWindow()
    {
        InitializeComponent();

        _client.OnLog += msg => Dispatcher.Invoke(() => Log($"[客户端] {msg}"));
        _client.OnConnectionChanged += connected => Dispatcher.Invoke(() => SetConnected(connected));
        _client.OnPushEvent += (name, data) => Dispatcher.Invoke(() =>
        {
            Log($"[事件] {name} {data?.ToJsonString() ?? ""}");
            if (name is "world.entered" or "world.exited" or "session.changed") _ = RefreshStateAsync();

            // Leaving a world drops every console toggle back to off, so holding on to
            // the old colours would leave the panel claiming cheats that are no longer
            // active in the session you load next.
            if (name is "world.exited" or "world.entered") ResetCheatColours();
        });

        BuildCheatButtons();
        Loaded += async (_, _) => await TryConnectAsync();
    }

    // ---------- connection ----------

    private async Task TryConnectAsync()
    {
        _gameDir ??= await Task.Run(GameLocator.Find);
        if (_gameDir is null)
        {
            Status($"找不到《森林之子》。请把它所在的文件夹路径写入 {GameLocator.OverrideFilePath}");
            Log($"[客户端] 未找到游戏目录；请创建 {GameLocator.OverrideFilePath} 并在其中写入安装路径");
            return;
        }

        Status("正在连接…");
        Log($"[客户端] 游戏目录：{_gameDir}");
        var ok = await _client.ConnectAsync(_gameDir);
        Status(ok ? "已连接。" : "连接失败 —— 游戏是否正在运行并已加载模组？");
        if (ok)
        {
            await RefreshStateAsync();
            await LoadItemsAsync();
            await LoadCommandsAsync();
        }
    }

    private async void OnConnectClick(object sender, RoutedEventArgs e) => await TryConnectAsync();

    private static string ModeLabel(string? mode) => mode switch
    {
        "sp" => "单人",
        "mp-host" => "多人·主机",
        "mp-client" => "多人·客户端",
        "unknown" => "未知",
        null or "" => "—",
        _ => mode,
    };

    private static string StatLabel(string key) => key switch
    {
        "health" => "生命",
        "stamina" => "耐力",
        "hydration" => "水分",
        "fullness" => "饱食",
        "rest" => "精力",
        "vitality" => "活力",
        "sickness" => "疾病",
        "strength" => "力量",
        "temperature" => "体温",
        _ => key,
    };

    private void SetConnected(bool connected)
    {
        StatusDot.Fill = connected
            ? (Brush)FindResource("Accent")
            : (Brush)FindResource("Danger");
        StatusText.Text = connected ? "已连接" : "未连接";
    }

    private async void OnRefreshStateClick(object sender, RoutedEventArgs e) => await RefreshStateAsync();

    private async Task RefreshStateAsync()
    {
        var r = await _client.SendAsync("state.get");
        if (!r.Ok) { Status($"state.get 失败：{r.Describe()}"); return; }

        WorldText.Text = (r.Result?["inWorld"]?.GetValue<bool>() ?? false) ? "在世界中" : "主菜单";
        ModeText.Text = ModeLabel(r.Result?["mode"]?.GetValue<string>());
        CheatsText.Text = (r.Result?["cheatsEnabled"]?.GetValue<bool>() ?? false) ? "已启用" : "关闭";
    }

    // ---------- items ----------

    private async void OnLoadItemsClick(object sender, RoutedEventArgs e) => await LoadItemsAsync();

    private async Task LoadItemsAsync()
    {
        Status("正在加载物品…");
        var r = await _client.SendAsync("item.list", timeoutMs: 30000);
        if (!r.Ok) { Status($"item.list 失败：{r.Describe()}"); return; }

        _allItems.Clear();
        if (r.Result?["items"] is JsonArray arr)
        {
            foreach (var n in arr)
            {
                if (n is null) continue;
                _allItems.Add(new ItemRow
                {
                    Id = n["id"]?.GetValue<int>() ?? 0,
                    Name = n["name"]?.GetValue<string>() ?? "",
                    InternalName = n["internalName"]?.GetValue<string>() ?? "",
                    MaxAmount = n["maxAmount"]?.GetValue<int>() ?? 0,
                    CanBeSpawned = n["canBeSpawned"]?.GetValue<bool>() ?? false,
                    CanBePlated = n["canBePlated"]?.GetValue<bool>() ?? false,
                    Type = n["type"]?.GetValue<string>() ?? "",
                });
            }
        }

        ApplyItemFilter();
        Status($"已加载 {_allItems.Count} 个物品。");
    }

    private void OnItemSearchChanged(object sender, TextChangedEventArgs e) => ApplyItemFilter();

    private void ApplyItemFilter()
    {
        var q = ItemSearch.Text?.Trim() ?? "";

        // Always project a NEW list. Assigning _allItems directly when the filter is
        // empty hands the grid back the same reference it already holds, and List<T>
        // raises no change notification — so a reload (e.g. after spawn.unlock) left
        // the grid showing stale rows while the count label updated. Self-contradicting.
        var view = _allItems.Where(i =>
            string.IsNullOrEmpty(q) ||
            i.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            i.InternalName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            i.Id.ToString() == q).ToList();

        ItemGrid.ItemsSource = view;
        ItemCountText.Text = $"显示 {view.Count} / 共 {_allItems.Count}";
    }

    /// <summary>First row of the selection — for operations that only make sense on one item.</summary>
    private ItemRow? SelectedItem => SelectedItems.FirstOrDefault();

    /// <summary>
    /// The whole selection, in the grid's display order rather than click order, so a
    /// shift-click range is processed top-to-bottom as the user sees it.
    /// </summary>
    private List<ItemRow> SelectedItems
    {
        get
        {
            var selected = ItemGrid.SelectedItems.OfType<ItemRow>().ToHashSet();
            if (selected.Count == 0) return new List<ItemRow>();
            return ItemGrid.Items.OfType<ItemRow>().Where(selected.Contains).ToList();
        }
    }

    private int Qty => int.TryParse(QtyBox.Text, out var q) && q > 0 ? q : 1;

    private void OnItemSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var n = ItemGrid.SelectedItems.Count;
        ModuleItemText.Text = n switch
        {
            0 => "未选择物品",
            1 => $"{SelectedItem?.Name}（ID {SelectedItem?.Id}）",
            _ => $"已选择 {n} 个物品",
        };

        // Load the item's real module state into the toggles. Since every toggle is
        // now sent on Apply, they have to start out matching the item, otherwise an
        // untouched box would silently switch something off.
        if (n == 1 && _client.IsConnected) _ = LoadModulesIntoToggles(SelectedItem!, quiet: true);
    }

    /// <summary>
    /// Sends one command per selected row and returns every response for the caller
    /// to interpret. Deliberately does NOT decide what "success" means: item.add
    /// returns ok=true with added=0 when the inventory is already at cap, so treating
    /// a protocol-level ok as an effect would report "succeeded" while nothing
    /// actually changed. Requests are pipelined by the plugin, so a large selection
    /// still resolves in roughly one batch.
    /// </summary>
    private async Task<List<(ItemRow row, CommandResponse resp)>> SendForSelectionAsync(
        string cmd, Func<ItemRow, JsonObject> argsFor)
    {
        var rows = SelectedItems;
        var tasks = rows.Select(row => (row, task: _client.SendAsync(cmd, argsFor(row)))).ToList();

        var results = new List<(ItemRow, CommandResponse)>(tasks.Count);
        foreach (var (row, task) in tasks) results.Add((row, await task));
        return results;
    }

    private static int IntOf(CommandResponse r, string key) =>
        r.Result?[key]?.GetValue<int>() ?? 0;

    private static bool BoolOf(CommandResponse r, string key) =>
        r.Result?[key]?.GetValue<bool>() ?? false;

    /// <summary>
    /// Reports what actually happened: a total effect count, plus how many items were
    /// no-ops and why. "0 added because everything is at cap" is a materially
    /// different outcome from "0 added because the command failed".
    /// </summary>
    private void ReportEffect(string action, string unit,
        List<(ItemRow row, CommandResponse resp)> results,
        Func<CommandResponse, int> effect,
        Func<CommandResponse, string?>? noOpReason = null)
    {
        var total = 0;
        var changed = 0;
        var noOp = 0;
        var failed = 0;
        string? firstProblem = null;
        var reasons = new List<string>();

        foreach (var (row, r) in results)
        {
            if (!r.Ok)
            {
                failed++;
                firstProblem ??= $"{row.Name}: {r.Describe()}";
                Log($"  {row.Name}：失败 {r.Describe()}");
                continue;
            }

            var n = effect(r);
            total += n;
            if (n > 0)
            {
                changed++;
                Log($"  {row.Name}：{n} {unit}");
            }
            else
            {
                noOp++;
                var why = noOpReason?.Invoke(r) ?? "无变化";
                reasons.Add(why);
                Log($"  {row.Name}：0 {unit}（{why}）");
            }
        }

        var parts = new List<string> { $"{action}：{total} {unit}，涉及 {changed} 个物品" };
        if (noOp > 0)
        {
            var common = reasons.GroupBy(x => x).OrderByDescending(g => g.Count()).First();
            parts.Add($"{noOp} 个无变化（{common.Key}）");
        }
        if (failed > 0) parts.Add($"{failed} 个失败 —— {firstProblem}");

        Status(string.Join("; ", parts));
    }

    private void ReportBatch(string action, int ok, int failed, string? firstError)
    {
        if (failed == 0) Status($"{action}：成功 {ok} 个物品。");
        else if (ok == 0) Status($"{action}：{failed} 个全部失败 —— {firstError}");
        else Status($"{action}：成功 {ok} 个，失败 {failed} 个 —— 首个错误：{firstError}");
    }

    private bool WantPlated => PlatedBox.IsChecked == true;

    private async void OnAddItemClick(object sender, RoutedEventArgs e)
    {
        var rows = SelectedItems;
        if (rows.Count == 0) { Status("请先选择一个或多个物品。"); return; }

        Log($"item.add x{Qty}{(WantPlated ? " 已镀层" : "")}，共 {rows.Count} 个物品");
        var results = await SendForSelectionAsync("item.add", row =>
        {
            var a = new JsonObject { ["item"] = row.Id, ["qty"] = Qty };
            if (WantPlated) a["plated"] = true;
            return a;
        });

        ReportEffect("添加", "件已添加", results,
            r => IntOf(r, "added"),
            r => BoolOf(r, "capped") ? "已达上限"
               : BoolOf(r, "refused") ? "游戏拒绝（槽位被占用或当前无法携带）"
               : "无变化");
    }

    private async void OnPlateItemClick(object sender, RoutedEventArgs e)
    {
        var rows = SelectedItems;
        if (rows.Count == 0) { Status("请先选择一个或多个物品。"); return; }

        // Filter to platable rather than firing doomed requests: with a big selection
        // the failures would drown the useful result.
        var platable = rows.Where(r => r.CanBePlated).ToList();
        if (platable.Count == 0)
        {
            Status($"所选 {rows.Count} 个物品中没有可镀层的。");
            return;
        }

        var ok = 0; var failed = 0; string? firstError = null;
        foreach (var row in platable)
        {
            var r = await _client.SendAsync("item.plate",
                new JsonObject { ["item"] = row.Id, ["plated"] = true, ["all"] = true });
            if (r.Ok) ok++;
            else { failed++; firstError ??= $"{row.Name}: {r.Describe()}"; }
        }

        var skippedNote = rows.Count > platable.Count ? $"（{rows.Count - platable.Count} 个不可镀层，已跳过）" : "";
        ReportBatch("镀层" + skippedNote, ok, failed, firstError);
    }

    private async void OnRemoveItemClick(object sender, RoutedEventArgs e)
    {
        var rows = SelectedItems;
        if (rows.Count == 0) { Status("请先选择一个或多个物品。"); return; }

        Log($"item.remove x{Qty}，共 {rows.Count} 个物品");
        var results = await SendForSelectionAsync("item.remove",
            row => new JsonObject { ["item"] = row.Id, ["qty"] = Qty });

        ReportEffect("移除", "件已移除", results,
            r => IntOf(r, "removed"),
            _ => "你未持有该物品");
    }

    private async void OnSpawnItemClick(object sender, RoutedEventArgs e)
    {
        var rows = SelectedItems;
        if (rows.Count == 0) { Status("请先选择一个或多个物品。"); return; }

        var at = (SpawnAtBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "look";
        var strategy = (StrategyBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "auto";

        Log($"item.spawn x{Qty}，位置 {at}，共 {rows.Count} 个物品");
        var results = await SendForSelectionAsync("item.spawn", row =>
        {
            var a = new JsonObject { ["item"] = row.Id, ["qty"] = Qty, ["at"] = at };
            if (strategy != "auto") a["strategy"] = strategy;
            if (WantPlated) a["plated"] = true;
            return a;
        });

        ReportEffect("生成", "件已生成", results, r => IntOf(r, "spawned"));
    }

    private async void OnReconClick(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is null) { Status("请先选择一个物品。"); return; }
        var r = await _client.SendAsync("recon.prefab", new JsonObject { ["item"] = SelectedItem.Id });
        Log($"recon.prefab {SelectedItem.Id} -> {r.Describe()}");
        Status(r.Ok ? $"Bolt 注册：{r.Result?["boltRegistered"]}，采用策略：{r.Result?["chosenStrategy"]}" : r.Describe());
    }

    // ---------- console ----------

    private async void OnLoadCommandsClick(object sender, RoutedEventArgs e) => await LoadCommandsAsync();

    private async Task LoadCommandsAsync()
    {
        Status("正在加载命令…");
        var r = await _client.SendAsync("console.list", timeoutMs: 30000);
        if (!r.Ok) { Status($"console.list 失败：{r.Describe()}"); return; }

        _allCommands.Clear();
        if (r.Result?["builtin"] is JsonArray arr)
        {
            foreach (var n in arr)
            {
                if (n is null) continue;
                _allCommands.Add(new CmdRow
                {
                    Name = n["name"]?.GetValue<string>() ?? "",
                    Args = n["args"]?.GetValue<string>() ?? "",
                    Hidden = n["hidden"]?.GetValue<bool>() ?? false,
                });
            }
        }
        if (r.Result?["dynamic"] is JsonArray dyn)
        {
            foreach (var n in dyn)
            {
                if (n is null) continue;
                _allCommands.Add(new CmdRow { Name = n.GetValue<string>(), Args = "string", Hidden = false });
            }
        }

        ApplyCmdFilter();
        Status($"已加载 {_allCommands.Count} 条命令。");
    }

    private void OnCmdSearchChanged(object sender, TextChangedEventArgs e) => ApplyCmdFilter();

    private void ApplyCmdFilter()
    {
        var q = CmdSearch.Text?.Trim() ?? "";
        // Same fresh-list rule as ApplyItemFilter — see the note there.
        var view = _allCommands
            .Where(c => string.IsNullOrEmpty(q) || c.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();

        CmdGrid.ItemsSource = view;
        CmdCountText.Text = $"显示 {view.Count} / 共 {_allCommands.Count}";
    }

    private void OnCmdSelected(object sender, SelectionChangedEventArgs e)
    {
        if (CmdGrid.SelectedItem is CmdRow row)
            CmdLine.Text = row.Args == "none" ? row.Name : row.Name + " ";
    }

    private async void OnCmdLineKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) await RunConsoleLineAsync();
    }

    private async void OnRunCommandClick(object sender, RoutedEventArgs e) => await RunConsoleLineAsync();

    private async Task RunConsoleLineAsync()
    {
        var line = CmdLine.Text?.Trim();
        if (string.IsNullOrEmpty(line)) return;

        var r = await _client.SendAsync("console.exec", new JsonObject { ["line"] = line });
        Log($"console.exec \"{line}\" -> {r.Describe()}");
        ShowCommandOutput(line, r);
        Status(r.Ok ? $"已执行 {r.Result?["command"]}（{r.Result?["dispatch"]}）。" : r.Describe());
    }

    /// <summary>Renders whatever the console printed while the command ran.</summary>
    private void ShowCommandOutput(string line, CommandResponse r)
    {
        CmdOutput.AppendText($"$ {line}{Environment.NewLine}");

        if (!r.Ok)
        {
            CmdOutput.AppendText($"  !! {r.Describe()}{Environment.NewLine}");
        }
        else if (r.Result?["output"] is JsonArray outArr && outArr.Count > 0)
        {
            foreach (var l in outArr)
                CmdOutput.AppendText($"  {l?.GetValue<string>()}{Environment.NewLine}");
        }
        else
        {
            CmdOutput.AppendText($"  （已执行，未捕获到控制台输出）{Environment.NewLine}");
        }

        CmdOutput.ScrollToEnd();
    }

    // ---------- item modules ----------

    /// <summary>
    /// The boolean toggles are plain on/off and every one of them is sent, so the
    /// panel says exactly what the item ends up with — a ticked box is on, an empty
    /// box is off, and there is no third state to misread.
    ///
    /// The safety that the old indeterminate state provided now comes from loading an
    /// item's real values into the toggles when it is selected, so a box the user
    /// never touches already holds the item's current setting and applying it is a
    /// no-op. Keys whose module the item does not have come back as "skipped".
    ///
    /// The numeric fields stay opt-in (blank = don't send): unlike a checkbox, a
    /// blank textbox has no sensible "off" value to fall back to.
    /// </summary>
    private JsonObject BuildModuleSpec()
    {
        var spec = new JsonObject();

        foreach (var t in BooleanToggles) spec[t.Key] = t.Box.IsChecked == true;

        void Int(string key, TextBox tb)
        {
            if (int.TryParse(tb.Text?.Trim(), out var v)) spec[key] = v;
        }
        Int("ammoCount", ModAmmoCount);
        Int("ammoType", ModAmmoType);
        Int("variant", ModVariant);

        if (float.TryParse(ModFill.Text?.Trim(), out var fill)) spec["fill"] = fill;

        return spec;
    }

    /// <summary>Module key -> its toggle, and where that key's value lives in a read.</summary>
    private (string Key, CheckBox Box, string Module, string Field)[] BooleanToggles => new[]
    {
        ("plating",            ModPlating,      "plating",         "plated"),
        ("pauseDecay",         ModPauseDecay,   "perishable",      "pauseDecay"),
        ("arrowUpgradeActive", ModArrowUpgrade, "arrowUpgrade",    "active"),
        ("gpsActive",          ModGpsActive,    "gpsLocator",      "isActive"),
        ("gpsPulse",           ModGpsPulse,     "gpsLocator",      "pulseIcon"),
        ("gpsBeep",            ModGpsBeep,      "gpsLocator",      "beepInRange"),
        ("limbFresh",          ModLimbFresh,    "dismemberedLimb", "isFresh"),
    };

    private async void OnReadModulesClick(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is null) { Status("请先在“物品”页签选择一个物品。"); return; }
        await LoadModulesIntoToggles(SelectedItem, quiet: false);
    }

    /// <summary>
    /// Reads an item's live module state and mirrors it into the toggles, so what is
    /// on screen is what the item currently is.
    /// </summary>
    private async Task LoadModulesIntoToggles(ItemRow item, bool quiet)
    {
        ModuleItemText.Text = $"{item.Name}（ID {item.Id}）";

        var r = await _client.SendAsync("item.modules", new JsonObject { ["item"] = item.Id });

        // A not-owned item is the normal case while browsing the catalogue, so on the
        // automatic path it must not shout — but the toggles still have to be cleared,
        // otherwise the previous item's settings would be applied to this one.
        if (!r.Ok)
        {
            SetToggles(null);
            ModuleReadout.Text = r.Describe();
            if (!quiet) Status(r.Describe());
            return;
        }

        var modules = r.Result?["modules"] as JsonObject;
        SetToggles(modules);

        ModuleReadout.Text = modules?.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true })
                             ?? "（此物品没有可用模块）";
        if (!quiet) Status($"已读取 {item.Name} 的模块。");
    }

    /// <summary>Null clears everything to off.</summary>
    private void SetToggles(JsonObject? modules)
    {
        foreach (var (_, box, module, field) in BooleanToggles)
        {
            var value = modules?[module]?[field];
            box.IsChecked = value?.GetValue<bool>() ?? false;
        }
    }

    private async void OnApplyModulesClick(object sender, RoutedEventArgs e)
    {
        var rows = SelectedItems;
        if (rows.Count == 0) { Status("请先在“物品”页签选择一个或多个物品。"); return; }

        var spec = BuildModuleSpec();

        // Single selection keeps the detailed applied/skipped readout; a multi
        // selection reports a batch summary, since one readout cannot show N items.
        if (rows.Count == 1)
        {
            var r = await _client.SendAsync("item.modules", new JsonObject
            {
                ["item"] = rows[0].Id,
                ["all"] = ModuleAllBox.IsChecked == true,
                ["set"] = spec,
            });
            Log($"item.modules set {rows[0].Id} -> {r.Describe()}");
            ReportModuleResult(r);
            return;
        }

        Log($"item.modules set for {rows.Count} item(s)");
        var results = await SendForSelectionAsync("item.modules", row => new JsonObject
        {
            ["item"] = row.Id,
            ["all"] = ModuleAllBox.IsChecked == true,
            ["set"] = JsonNode.Parse(spec.ToJsonString())!, // detach: a node has one parent
        });

        // "applied" counts keys that actually took, so a module the item lacks shows
        // up as unchanged rather than as a success.
        ReportEffect("模块", "项已应用", results,
            r => (r.Result?["applied"] as JsonArray)?.Count ?? 0,
            r =>
            {
                var skipped = r.Result?["skipped"] as JsonArray;
                return skipped is { Count: > 0 }
                    ? skipped[0]?.GetValue<string>() ?? "全部键已跳过"
                    : "没有键生效";
            });

        var effective = results.Count(x => x.resp.Ok && ((x.resp.Result?["applied"] as JsonArray)?.Count ?? 0) > 0);
        ModuleReadout.Text = $"已应用到所选的 {results.Count} 个物品中的 {effective} 个。\r\n逐项明细请查看“日志”页签。";
    }

    private async void OnAddWithModulesClick(object sender, RoutedEventArgs e)
    {
        var rows = SelectedItems;
        if (rows.Count == 0) { Status("请先在“物品”页签选择一个或多个物品。"); return; }

        var spec = BuildModuleSpec();

        if (rows.Count == 1)
        {
            var r = await _client.SendAsync("item.add", new JsonObject
            {
                ["item"] = rows[0].Id,
                ["qty"] = Qty,
                ["modules"] = spec,
            });
            Log($"item.add with modules {rows[0].Id} -> {r.Describe()}");
            ReportModuleResult(r);
            return;
        }

        Log($"item.add with modules for {rows.Count} item(s)");
        var results = await SendForSelectionAsync("item.add", row => new JsonObject
        {
            ["item"] = row.Id,
            ["qty"] = Qty,
            ["modules"] = JsonNode.Parse(spec.ToJsonString())!,
        });

        ReportEffect("带模块添加", "件已添加", results,
            r => IntOf(r, "added"),
            r => BoolOf(r, "capped") ? "已达上限"
               : BoolOf(r, "refused") ? "游戏拒绝" : "无变化");
    }

    /// <summary>Surfaces applied/skipped explicitly — a skipped key is the useful signal.</summary>
    private void ReportModuleResult(CommandResponse r)
    {
        if (!r.Ok) { ModuleReadout.Text = r.Describe(); Status(r.Describe()); return; }

        var sb = new System.Text.StringBuilder();
        foreach (var key in new[] { "applied", "modulesApplied" })
        {
            if (r.Result?[key] is JsonArray arr && arr.Count > 0)
                sb.AppendLine("已应用：" + string.Join(", ", arr.Select(x => x?.GetValue<string>())));
        }
        foreach (var key in new[] { "skipped", "modulesSkipped" })
        {
            if (r.Result?[key] is JsonArray arr && arr.Count > 0)
                foreach (var s in arr) sb.AppendLine("已跳过：" + s?.GetValue<string>());
        }
        if (r.Result?["modules"] is JsonNode mods)
            sb.AppendLine().AppendLine(mods.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));

        ModuleReadout.Text = sb.Length > 0 ? sb.ToString() : r.Describe();
        Status("完成 —— 请查看上方的“已应用/已跳过”。");
    }

    private void OnClearModulesClick(object sender, RoutedEventArgs e)
    {
        SetToggles(null);
        foreach (var tb in new[] { ModAmmoCount, ModAmmoType, ModVariant, ModFill })
            tb.Text = "";
        Status("已清空输入 —— 所有开关已关闭。");
    }

    // ---------- player ----------

    private async void OnPlayerGetClick(object sender, RoutedEventArgs e) => await LoadPlayerStatsAsync();

    private async Task LoadPlayerStatsAsync()
    {
        var r = await _client.SendAsync("player.get");
        if (!r.Ok) { Status($"player.get 失败：{r.Describe()}"); return; }

        var rows = new List<StatRow>();
        if (r.Result?["stats"] is JsonObject stats)
        {
            foreach (var kv in stats)
            {
                if (kv.Value is not JsonObject o) continue;
                if (o["current"] is null) continue; // stat unavailable
                rows.Add(new StatRow
                {
                    Name = StatLabel(kv.Key),
                    Current = o["current"]?.GetValue<float>() ?? 0,
                    Max = o["max"]?.GetValue<float>() ?? 0,
                    Min = o["min"]?.GetValue<float>() ?? 0,
                    Regen = o["regenRate"]?.GetValue<float>() ?? 0,
                    Fade = o["fadeRate"]?.GetValue<float>() ?? 0,
                    Writable = o["writable"]?.GetValue<bool>() ?? true,
                    TargetHealth = o["targetHealth"]?.GetValue<float>(),
                });
            }
        }

        StatGrid.ItemsSource = rows;
        Status($"已读取 {rows.Count} 项状态。");
    }

    private string SelectedStat =>
        (StatBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "health";

    private async void OnPlayerSetClick(object sender, RoutedEventArgs e)
    {
        if (!float.TryParse(StatValue.Text, out var val)) { Status("请输入一个数字。"); return; }
        var r = await _client.SendAsync("player.set",
            new JsonObject { ["stat"] = SelectedStat, ["value"] = val });
        Log($"player.set {SelectedStat}={val} -> {r.Describe()}");
        ReportStatSet(SelectedStat, r);
    }

    private async void OnPlayerMaxClick(object sender, RoutedEventArgs e)
    {
        var r = await _client.SendAsync("player.set",
            new JsonObject { ["stat"] = SelectedStat, ["max"] = true });
        Log($"player.set {SelectedStat}=max -> {r.Describe()}");
        ReportStatSet(SelectedStat, r);
    }

    /// <summary>
    /// Reports what the game actually did, not that the command returned ok. A write
    /// the game silently clamps or regenerates away must not read as success.
    /// </summary>
    private async void ReportStatSet(string stat, CommandResponse r)
    {
        if (!r.Ok) { Status(r.Describe()); return; }

        var before = r.Result?["before"]?.GetValue<float>();
        var after = r.Result?["after"]?.GetValue<float>();
        var changed = r.Result?["changed"]?.GetValue<bool>() ?? false;
        var note = r.Result?["note"]?.GetValue<string>();

        var msg = changed
            ? $"{StatLabel(stat)}：{before:0.##} → {after:0.##}"
            : $"{StatLabel(stat)}：未变化（仍为 {after:0.##}）";
        if (!string.IsNullOrEmpty(note)) msg += $" — {note}";

        Status(msg);
        await LoadPlayerStatsAsync();
    }

    private async void OnPlayerRestoreClick(object sender, RoutedEventArgs e)
    {
        var r = await _client.SendAsync("player.restore");
        Log($"player.restore -> {r.Describe()}");
        Status(r.Ok ? "已恢复。" : r.Describe());
        if (r.Ok) await LoadPlayerStatsAsync();
    }

    // ---------- tools ----------

    private async void OnSpawnUnlockClick(object sender, RoutedEventArgs e)
    {
        var r = await _client.SendAsync("spawn.unlock");
        Log($"spawn.unlock -> {r.Describe()}");
        Status(r.Ok ? $"已为 spawnitem 解锁 {r.Result?["unlocked"]} 件物品。" : r.Describe());
        if (r.Ok) await LoadItemsAsync();
    }

    private async void OnSpawnRestoreClick(object sender, RoutedEventArgs e)
    {
        var r = await _client.SendAsync("spawn.restore");
        Log($"spawn.restore -> {r.Describe()}");
        Status(r.Ok ? $"已还原 {r.Result?["restored"]} 个标记。" : r.Describe());
        if (r.Ok) await LoadItemsAsync();
    }

    // ---------- cheat toggles ----------

    private readonly Dictionary<string, bool> _cheatOn = new();
    private readonly Dictionary<string, Button> _cheatButtons = new();

    /// <summary>
    /// Builds the cheat buttons from <see cref="CheatDef.All"/>. Generated rather than
    /// declared in XAML so the extended set can be grouped and hidden behind one flag
    /// instead of being duplicated in markup.
    /// </summary>
    private void BuildCheatButtons()
    {
        foreach (var def in CheatDef.All.Where(d => d.Core))
            CheatCorePanel.Children.Add(MakeCheatButton(def));

        foreach (var group in CheatDef.All.Where(d => !d.Core).GroupBy(d => d.Group))
        {
            CheatMoreSection.Children.Add(new TextBlock
            {
                Text = group.Key,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 6, 0, 4),
            });

            var panel = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            foreach (var def in group) panel.Children.Add(MakeCheatButton(def));
            CheatMoreSection.Children.Add(panel);
        }
    }

    private Button MakeCheatButton(CheatDef def)
    {
        var b = new Button
        {
            Content = def.Label,
            Style = (Style)FindResource("CheatButton"),
            Tag = def,
            ToolTip = def.Tip is null ? def.Command : $"{def.Command}\n{def.Tip}",
        };
        b.Click += OnCheatClick;

        _cheatButtons[def.Command] = b;
        if (def.HasState) PaintCheat(def, false);
        return b;
    }

    private void PaintCheat(CheatDef def, bool on)
    {
        if (!_cheatButtons.TryGetValue(def.Command, out var b)) return;

        _cheatOn[def.Command] = on;
        b.Background = (Brush)FindResource(on ? "OnFill" : "OffFill");
        b.BorderBrush = (Brush)FindResource(on ? "OnEdge" : "OffEdge");
        b.Foreground = (Brush)FindResource(on ? "OnText" : "OffText");
        b.Content = on ? $"{def.Label}  ●" : def.Label;
    }

    private async void OnCheatClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: CheatDef def }) return;

        if (def.Kind == CheatKind.Action)
        {
            var ar = await _client.SendAsync("console.exec", new JsonObject { ["line"] = def.Command });
            Log($"console.exec \"{def.Command}\" -> {ar.Describe()}");
            Status(ar.Ok ? $"已执行 {def.Command}。" : ar.Describe());
            return;
        }

        var want = !_cheatOn.GetValueOrDefault(def.Command);
        var (ok, detail) = await SetCheatAsync(def, want);

        // Only paint the new state if the call actually went through; a failed toggle
        // that still turned the button green would be lying about the game.
        if (ok) { PaintCheat(def, want); Status($"{def.Label}：{(want ? "开" : "关")}{detail}"); }
        else Status($"{def.Label} 失败 —— {detail}");
    }

    private async Task<(bool ok, string detail)> SetCheatAsync(CheatDef def, bool on)
    {
        if (def.Kind == CheatKind.Plugin)
        {
            var pr = await _client.SendAsync(def.Command, new JsonObject { ["enabled"] = on });
            Log($"{def.Command} {on} -> {pr.Describe()}");
            if (!pr.Ok) return (false, pr.Describe());

            // These report the field back, so the button can show the truth.
            var real = pr.Result?["infiniteItems"]?.GetValue<bool>()
                       ?? pr.Result?["instantBuild"]?.GetValue<bool>();
            return (true, real is null || real == on ? "" : $"（游戏回报 {real}）");
        }

        // Flip commands take no argument — the game toggles them itself, so all the
        // app can do is send the bare command and track parity.
        var line = def.Kind == CheatKind.Flip ? def.Command : $"{def.Command} {(on ? "on" : "off")}";
        var r = await _client.SendAsync("console.exec", new JsonObject { ["line"] = line });
        Log($"console.exec \"{line}\" -> {r.Describe()}");
        return r.Ok ? (true, "") : (false, r.Describe());
    }

    private void OnShowMoreCheatsClick(object sender, RoutedEventArgs e)
    {
        var showing = CheatMoreSection.Visibility == Visibility.Visible;
        CheatMoreSection.Visibility = showing ? Visibility.Collapsed : Visibility.Visible;
        ShowMoreButton.Content = showing ? "显示更多命令  ▾" : "收起额外命令  ▴";
    }

    private void ResetCheatColours()
    {
        foreach (var def in CheatDef.All.Where(d => d.HasState)) PaintCheat(def, false);
    }

    private async void OnResyncCheatsClick(object sender, RoutedEventArgs e) => await ResyncCheatsAsync();

    /// <summary>
    /// Re-reads the states the game will actually report and resets the rest to off.
    /// Only the plugin-backed entries can be read; console toggles are write-only, so
    /// this is a "start from a known baseline" button rather than a true refresh.
    /// </summary>
    private async Task ResyncCheatsAsync()
    {
        foreach (var def in CheatDef.All.Where(d => d.HasState && d.Kind != CheatKind.Plugin))
            PaintCheat(def, false);

        var read = 0;
        foreach (var def in CheatDef.All.Where(d => d.Kind == CheatKind.Plugin))
        {
            var r = await _client.SendAsync(def.Command);   // no 'enabled' arg = report only
            if (!r.Ok) { PaintCheat(def, false); continue; }

            var real = r.Result?["infiniteItems"]?.GetValue<bool>()
                       ?? r.Result?["instantBuild"]?.GetValue<bool>() ?? false;
            PaintCheat(def, real);
            read++;
        }
        Status($"已重新同步。从游戏读取到 {read} 项状态；其余已重置为关闭。");
    }

    private async void OnAllCheatsOffClick(object sender, RoutedEventArgs e)
    {
        // Flip entries are skipped: sending the bare command again would turn something
        // ON if the app's parity is wrong, which is the opposite of what this promises.
        var on = CheatDef.All.Where(d => d.Kind is CheatKind.OnOff or CheatKind.Plugin
                                         && _cheatOn.GetValueOrDefault(d.Command)).ToList();
        if (on.Count == 0) { Status("当前没有显示为开启的项。"); return; }

        var turnedOff = 0;
        foreach (var def in on)
        {
            var (ok, _) = await SetCheatAsync(def, false);
            if (ok) { PaintCheat(def, false); turnedOff++; }
        }

        var flips = CheatDef.All.Count(d => d.Kind == CheatKind.Flip && _cheatOn.GetValueOrDefault(d.Command));
        Status(flips > 0
            ? $"已关闭 {turnedOff}/{on.Count} 项。另有 {flips} 条翻转式命令已跳过 —— 请逐个手动点击。"
            : $"已关闭 {turnedOff}/{on.Count} 项。");
    }

    private async void OnConsoleUnlockClick(object sender, RoutedEventArgs e)
    {
        var r = await _client.SendAsync("console.unlock");
        Log($"console.unlock -> {r.Describe()}");
        Status(r.Ok ? "控制台/作弊已解锁。" : r.Describe());
    }

    private async void OnIntrospectClick(object sender, RoutedEventArgs e)
    {
        var r = await _client.SendAsync("console.introspect", timeoutMs: 30000);
        if (!r.Ok) { Status(r.Describe()); Log($"console.introspect -> {r.Describe()}"); return; }

        var avail = r.Result?["availableCount"]?.GetValue<int>() ?? 0;
        var auto = r.Result?["autocompleteCount"]?.GetValue<int>() ?? 0;
        var hidden = r.Result?["hiddenCount"]?.GetValue<int>() ?? 0;
        Log($"console.introspect -> 可调度={avail} 自动补全={auto} 隐藏={hidden}");
        Status(auto == 0
            ? "自动补全列表为空 —— 请先在游戏内打开一次控制台（F1），然后重试。"
            : $"可调度={avail}，自动补全={auto}，隐藏={hidden}");
        if (r.Ok) await LoadCommandsAsync();
    }

    // ---------- misc ----------

    private void OnClearLogClick(object sender, RoutedEventArgs e) => LogBox.Clear();

    private const int MaxLogChars = 200_000;

    private void Log(string msg)
    {
        // Bound both the per-line length and the total: item.list logs its entire
        // result JSON, which is hundreds of KB and makes the tab unusable otherwise.
        if (msg.Length > 2000) msg = msg[..2000] + $"…（+{msg.Length - 2000} 字符）";

        LogBox.AppendText($"{DateTime.Now:HH:mm:ss}  {msg}{Environment.NewLine}");
        if (LogBox.Text.Length > MaxLogChars)
            LogBox.Text = LogBox.Text[^(MaxLogChars / 2)..];

        LogBox.ScrollToEnd();
    }

    private void Status(string msg) => StatusBar.Text = msg;
}
