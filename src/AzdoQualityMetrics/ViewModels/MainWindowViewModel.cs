using AzdoQualityMetrics.Export;
using AzdoQualityMetrics.Interfaces;
using AzdoQualityMetrics.Models;
using AzdoQualityMetrics.Services;
using AzdoQualityMetrics.Logging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using System.Collections.ObjectModel;
using System.Diagnostics;

namespace AzdoQualityMetrics.ViewModels;
public partial class MainWindowViewModel : ObservableObject
{
 private readonly IAzureDevOpsClient _api; private readonly IConfigurationService _config; private readonly KpiCalculationService _kpi; private readonly DateRangeCalculationService _dates; private readonly DeliveryQualificationService _qualification; private readonly CsvExportService _csv; private readonly ILogger<MainWindowViewModel> _logger; private CancellationTokenSource? _cts; private Window? _window;
 public ObservableCollection<AreaNode> Areas {get;}=new(); public ObservableCollection<string> WorkItemTypes {get;}=new(); public ObservableCollection<string> CompletedStates {get;}=new(); public ObservableCollection<SelectableOption> WorkItemTypeOptions {get;}=new(); public ObservableCollection<SelectableOption> CompletedStateOptions {get;}=new(); public Array QualificationModes {get;}=Enum.GetValues(typeof(DeliveryQualificationMode)); public Array PeriodUnits {get;}=Enum.GetValues(typeof(PeriodUnit)); public string[] LogFilters {get;}={"All","Information","Warning","Error","Debug"}; public ObservableCollection<WorkItemRecord> Bugs {get;}=new(); public ObservableCollection<WorkItemRecord> Delivered {get;}=new(); public ObservableCollection<UiLogEntry> Logs {get;}
 [ObservableProperty] private int selectedTabIndex;
 public string LogText => string.Join(Environment.NewLine, FilteredLogs.Select(x => $"{x.Timestamp:HH:mm:ss.fff} [{x.Level}] {x.Message}"));
 [ObservableProperty] private string organization=""; [ObservableProperty] private string project=""; [ObservableProperty] private string connectionStatus="Not connected"; [ObservableProperty] private string operation="Ready"; [ObservableProperty] private double progress; [ObservableProperty] private bool isBusy; [ObservableProperty] private DateTimeOffset? startDate=DateTimeOffset.Now.Date.AddDays(-55); [ObservableProperty] private DateTimeOffset? endDate=DateTimeOffset.Now.Date; [ObservableProperty] private int periodValue=8; [ObservableProperty] private PeriodUnit periodUnit=PeriodUnit.Weeks; [ObservableProperty] private DeliveryQualificationMode qualificationMode=DeliveryQualificationMode.LastDoneTransitionInPeriod; [ObservableProperty] private int registeredBugs; [ObservableProperty] private double deliveredEffort; [ObservableProperty] private int deliveredWorkItems; [ObservableProperty] private double bugsPer100Effort; [ObservableProperty] private string metadata="No calculation performed"; [ObservableProperty] private string bugSearch=""; [ObservableProperty] private string deliveredSearch=""; [ObservableProperty] private string logFilter="All";
 public IEnumerable<WorkItemRecord> FilteredBugs=>Bugs.Where(x=>string.IsNullOrWhiteSpace(BugSearch)||$"{x.Id} {x.Title} {x.AreaPath}".Contains(BugSearch,StringComparison.OrdinalIgnoreCase)).ToList(); public IEnumerable<WorkItemRecord> FilteredDelivered=>Delivered.Where(x=>string.IsNullOrWhiteSpace(DeliveredSearch)||$"{x.Id} {x.Title} {x.WorkItemType}".Contains(DeliveredSearch,StringComparison.OrdinalIgnoreCase)).ToList(); public IEnumerable<UiLogEntry> FilteredLogs=>Logs.Where(x=>LogFilter=="All"||x.Level.Equals(LogFilter,StringComparison.OrdinalIgnoreCase));
 public MainWindowViewModel(IAzureDevOpsClient api,IConfigurationService config,KpiCalculationService kpi,DateRangeCalculationService dates,DeliveryQualificationService qualification,CsvExportService csv,ILogger<MainWindowViewModel> logger,UiLogSink logSink){Logs=logSink.Entries;Logs.CollectionChanged+=(_,_)=>{OnPropertyChanged(nameof(FilteredLogs));OnPropertyChanged(nameof(LogText));};_api=api;_config=config;_kpi=kpi;_dates=dates;_qualification=qualification;_csv=csv;_logger=logger;Organization=config.Settings.Organization;Project=config.Settings.Project;AddLog("Information","Application started");AddLog("Information","Configuration loaded");}
 public void Attach(Window window)=>_window=window;
 private bool _initialized;
 public async Task InitializeAsync()
 {
     if (_initialized) return;
     _initialized=true;
     if (string.IsNullOrWhiteSpace(Organization) || string.IsNullOrWhiteSpace(Project)) return;
     await RunAsync("Loading startup metadata…", async ct =>
     {
         if (!await _api.ConnectAsync(ct)) throw new InvalidOperationException("Azure DevOps connection could not be verified.");
         ConnectionStatus="Connected";
         var areasTask=_api.GetAreasAsync(ct);
         var typesTask=_api.GetWorkItemTypesAsync(ct);
         var statesTask=_api.GetStatesAsync(ct);
         await Task.WhenAll(areasTask,typesTask,statesTask);
         Areas.Clear(); foreach(var a in await areasTask) Areas.Add(a);
         WorkItemTypes.Clear(); WorkItemTypeOptions.Clear();
         foreach(var t in await typesTask){WorkItemTypes.Add(t.Name);WorkItemTypeOptions.Add(new SelectableOption(t.Name,t.Name is "Product Backlog Item" or "User Story"));}
         CompletedStates.Clear(); CompletedStateOptions.Clear();
         foreach(var state in (await statesTask).Where(x=>x.Category=="Completed").Select(x=>x.Name).Distinct()){CompletedStates.Add(state);CompletedStateOptions.Add(new SelectableOption(state,true));}
         _logger.LogInformation("Startup metadata loaded: {Areas} area roots, {Types} types, {States} completed states",Areas.Count,WorkItemTypes.Count,CompletedStates.Count);
     });
 }

 partial void OnBugSearchChanged(string value)=>OnPropertyChanged(nameof(FilteredBugs)); partial void OnDeliveredSearchChanged(string value)=>OnPropertyChanged(nameof(FilteredDelivered)); partial void OnLogFilterChanged(string value){OnPropertyChanged(nameof(FilteredLogs));OnPropertyChanged(nameof(LogText));}
 partial void OnEndDateChanged(DateTimeOffset? value){if(value is not null && StartDate is not null && value.Value.Date>=StartDate.Value.Date)PeriodValue=_dates.PeriodValue(StartDate.Value.DateTime.Date,value.Value.DateTime.Date,PeriodUnit);}
 partial void OnStartDateChanged(DateTimeOffset? value){if(value is not null && EndDate is not null && value.Value.Date<=EndDate.Value.Date)PeriodValue=_dates.PeriodValue(value.Value.DateTime.Date,EndDate.Value.DateTime.Date,PeriodUnit);}
 partial void OnPeriodValueChanged(int value){if(value>0){var end=(EndDate ?? DateTimeOffset.Now.Date).DateTime.Date;var range=_dates.FromPeriod(end,value,PeriodUnit);StartDate=new DateTimeOffset(range.Start,TimeSpan.Zero);}}
 partial void OnPeriodUnitChanged(PeriodUnit value){if(PeriodValue>0){var end=(EndDate ?? DateTimeOffset.Now.Date).DateTime.Date;var range=_dates.FromPeriod(end,PeriodValue,value);StartDate=new DateTimeOffset(range.Start,TimeSpan.Zero);}}
 [RelayCommand] private async Task ConnectAsync(){await RunAsync("Connecting…",async ct=>{await _config.SaveConnectionAsync(Organization,Project,ct);await _api.ConnectAsync(ct);ConnectionStatus="Connected";AddLog("Information","Connected to Azure DevOps");});}
 [RelayCommand] private async Task RefreshAreasAsync(){await RunAsync("Loading areas…",async ct=>{Areas.Clear();foreach(var a in await _api.GetAreasAsync(ct))Areas.Add(a);AddLog("Information",$"Loaded {Areas.Count} area roots");});}
 [RelayCommand] private async Task RefreshTypesAsync(){await RunAsync("Loading work item types…",async ct=>{WorkItemTypes.Clear();WorkItemTypeOptions.Clear();foreach(var t in await _api.GetWorkItemTypesAsync(ct)){WorkItemTypes.Add(t.Name);WorkItemTypeOptions.Add(new SelectableOption(t.Name,t.Name is "Product Backlog Item" or "User Story"));}AddLog("Information",$"Loaded {WorkItemTypes.Count} work item types");});}
 [RelayCommand] private async Task RefreshStatesAsync(){await RunAsync("Loading states…",async ct=>{CompletedStates.Clear();CompletedStateOptions.Clear();foreach(var state in (await _api.GetStatesAsync(ct)).Where(x=>x.Category=="Completed").Select(x=>x.Name).Distinct()){CompletedStates.Add(state);CompletedStateOptions.Add(new SelectableOption(state,true));}AddLog("Information",$"Loaded {CompletedStates.Count} completed states");});}
 [RelayCommand] private async Task GoAsync(){await RunAsync("Calculating KPI…",async ct=>{var sw=Stopwatch.StartNew();var areas=FlattenSelected(Areas).ToList();var selectedTypes=WorkItemTypeOptions.Where(x=>x.IsSelected).Select(x=>x.Name).ToList();var selectedStates=CompletedStateOptions.Where(x=>x.IsSelected).Select(x=>x.Name).ToList();var start=(StartDate ?? DateTimeOffset.Now.Date).DateTime.Date;var end=(EndDate ?? DateTimeOffset.Now.Date).DateTime.Date;if(end<start)throw new InvalidOperationException("End date must not precede start date.");var req=new CalculationRequest(start,end,areas,selectedTypes,selectedStates,QualificationMode);_logger.LogInformation("KPI calculation started: {Start:yyyy-MM-dd} to {End:yyyy-MM-dd}; areas: {Areas}; types: {Types}; states: {States}; mode: {Mode}",start,end,string.Join(", ",areas),string.Join(", ",selectedTypes),string.Join(", ",selectedStates),QualificationMode);var bugIds=await _api.QueryWorkItemIdsAsync(req,true,ct);var deliveryIds=await _api.QueryWorkItemIdsAsync(req,false,ct);_logger.LogInformation("WIQL returned {Bugs} bug IDs and {Delivery} delivery IDs",bugIds.Count,deliveryIds.Count);var bugRows=await _api.GetWorkItemsAsync(bugIds,ct);var deliveryRows=await _api.GetWorkItemsAsync(deliveryIds,ct);var countedBugs=bugRows.Where(x=>x.CreatedDate?.Date>=start&&x.CreatedDate?.Date<=end).DistinctBy(x=>x.Id).ToList();var mode=req.QualificationMode;
var qualified=new System.Collections.Concurrent.ConcurrentDictionary<int,WorkItemRecord>();
var completed=0;
Operation=$"Processing {deliveryRows.Count} delivery candidates (max 6 concurrent)…";
var progressReporter=new Progress<int>(_=>
{
    var current=Volatile.Read(ref completed);
    if(!IsBusy || !Operation.StartsWith("Processing",StringComparison.Ordinal))return;
    Operation=$"Processing {current} of {deliveryRows.Count} delivery candidates…";
    Progress=deliveryRows.Count==0?100:100.0*current/deliveryRows.Count;
});
await Parallel.ForEachAsync(deliveryRows,new ParallelOptions{MaxDegreeOfParallelism=6,CancellationToken=ct},async (item,token)=>
{
    var updates=await _api.GetUpdatesAsync(item.Id,token);
    if(_qualification.Qualifies(updates,start,end,selectedStates,mode,out var done))
    {
        if(item.Effort is null)_logger.LogWarning("Work item {Id} excluded: missing Effort field",item.Id);
        else
        {
            item.DoneDate=done;
            item.QualificationMode=mode.ToString();
            qualified.TryAdd(item.Id,item);
            _logger.LogDebug("Included delivery {Id}: date {Date}, effort {Effort}",item.Id,done,item.Effort);
        }
    }
    else _logger.LogDebug("Excluded delivery {Id}: no qualifying state transition in period",item.Id);
    ((IProgress<int>)progressReporter).Report(Interlocked.Increment(ref completed));
});
Bugs.Clear(); foreach(var item in countedBugs) Bugs.Add(item);
Delivered.Clear();
foreach(var item in deliveryRows.DistinctBy(x=>x.Id))if(qualified.ContainsKey(item.Id))Delivered.Add(item);
Progress=100;
Operation="Finalizing KPI…";
_logger.LogInformation("Processed {Candidates} delivery candidates; {Qualified} qualified with effort",deliveryRows.Count,qualified.Count);
var result=_kpi.Calculate(Bugs,Delivered);RegisteredBugs=result.Bugs;DeliveredEffort=result.Effort;DeliveredWorkItems=result.DeliveredWorkItems;BugsPer100Effort=result.BugsPer100Effort;sw.Stop();Metadata=$"Areas: {areas.Count} | States: {selectedStates.Count} | Mode: {QualificationMode} | Duration: {sw.Elapsed.TotalSeconds:0.0}s | Retrieved: {bugIds.Count+deliveryIds.Count}";_logger.LogInformation("Calculation completed: {Bugs} bugs, {Effort} effort, {Items} delivered items, KPI {Kpi:0.00}",RegisteredBugs,DeliveredEffort,DeliveredWorkItems,BugsPer100Effort);OnPropertyChanged(nameof(FilteredBugs));OnPropertyChanged(nameof(FilteredDelivered));SelectedTabIndex=0;});}
 [RelayCommand] private void Cancel(){_cts?.Cancel();Operation="Cancelling…";}
 [RelayCommand] private async Task ExportBugsAsync()=>await ExportAsync("Export registered bugs",(p,ct)=>_csv.ExportBugsAsync(p,Bugs,ct),"bugs.csv");
 [RelayCommand] private async Task ExportDeliveredAsync()=>await ExportAsync("Export delivered work",(p,ct)=>_csv.ExportDeliveredAsync(p,Delivered,ct),"delivered-work.csv");
 [RelayCommand] private async Task ExportKpiAsync()=>await ExportAsync("Export KPI summary",(p,ct)=>_csv.ExportKpiAsync(p,new KpiResult(RegisteredBugs,DeliveredEffort,DeliveredWorkItems,BugsPer100Effort),ct),"kpi-summary.csv");
 private async Task ExportAsync(string title,Func<string,CancellationToken,Task> action,string name){if(_window is null)return;var file=await _window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions{Title=title,SuggestedFileName=name,FileTypeChoices=new[]{new FilePickerFileType("CSV") {Patterns=new[]{"*.csv"}}}});if(file is not null)await action(file.Path.LocalPath,CancellationToken.None);}
 [RelayCommand] private Task OpenLogFolderAsync(){var path=Path.Combine(AppContext.BaseDirectory,"logs");Directory.CreateDirectory(path);try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}catch(Exception ex){AddLog("Error",ex.Message);}return Task.CompletedTask;}
 private async Task RunAsync(string label,Func<CancellationToken,Task> action){if(IsBusy)return;_cts=new CancellationTokenSource();IsBusy=true;Progress=0;Operation=label;try{await action(_cts.Token);Operation="Ready";}catch(OperationCanceledException){Operation="Cancelled";AddLog("Warning","Operation cancelled by user");}catch(Exception ex){_logger.LogError(ex,"Operation failed: {Operation}",label);Operation=$"{label} failed: {ex.Message}";LogFilter="All";SelectedTabIndex=1;if(label=="Connecting…" || label=="Loading startup metadata…")ConnectionStatus="Error";}finally{IsBusy=false;_cts.Dispose();_cts=null;}}
 private static IEnumerable<string> FlattenSelected(IEnumerable<AreaNode> nodes){foreach(var n in nodes){if(n.IsSelected){yield return n.Path;continue;}foreach(var p in FlattenSelected(n.Children))yield return p;}}
 [RelayCommand] private void ClearLogs()=>Logs.Clear();
 [RelayCommand] private async Task CopyLogsAsync(){if(_window?.Clipboard is { } clipboard)await clipboard.SetTextAsync(LogText);}
 private void AddLog(string level,string message){if(level=="Error")_logger.LogError("{Message}",message);else if(level=="Warning")_logger.LogWarning("{Message}",message);else _logger.LogInformation("{Message}",message);OnPropertyChanged(nameof(FilteredLogs));}
}
