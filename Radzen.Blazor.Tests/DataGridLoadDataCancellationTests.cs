using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Xunit;

namespace Radzen.Blazor.Tests;

public class DataGridLoadDataCancellationTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public record Row(int Id);

    private static readonly Row[] Source = Enumerable.Range(1, 6).Select(id => new Row(id)).ToArray();

    [Fact]
    public async Task NextLoadCancelsThePreviousLoadDataToken()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe);
        var firstStarted = NewSignal();
        probe.Behavior = async args =>
        {
            firstStarted.TrySetResult(args);
            await Task.Delay(System.Threading.Timeout.Infinite, args.CancellationToken);
        };

        var first = component.InvokeAsync(() => component.Instance.Reload());
        var firstArgs = await firstStarted.Task.WaitAsync(Timeout);
        Assert.False(firstArgs.CancellationToken.IsCancellationRequested);

        probe.Behavior = _ => Task.CompletedTask;
        await component.InvokeAsync(() => component.Instance.Reload()).WaitAsync(Timeout);
        await first.WaitAsync(Timeout);

        Assert.True(firstArgs.CancellationToken.IsCancellationRequested);
        Assert.NotSame(firstArgs, probe.Loads.Last());
        Assert.False(probe.Loads.Last().CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public async Task DisposeCancelsThePendingLoadDataToken()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe);
        var started = NewSignal();
        probe.Behavior = async args =>
        {
            started.TrySetResult(args);
            await Task.Delay(System.Threading.Timeout.Infinite, args.CancellationToken);
        };

        var pending = component.InvokeAsync(() => component.Instance.Reload());
        var pendingArgs = await started.Task.WaitAsync(Timeout);

        context.DisposeComponents();
        await pending.WaitAsync(Timeout);

        Assert.True(pendingArgs.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public async Task OperationCanceledExceptionWithoutCancellationPropagates()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe);
        probe.Behavior = _ => throw new OperationCanceledException();

        await Assert.ThrowsAsync<OperationCanceledException>(() => component.InvokeAsync(() => component.Instance.Reload()).WaitAsync(Timeout));
    }

    [Fact]
    public async Task AsyncOperationCanceledExceptionWithoutCancellationPropagates()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe);
        probe.Behavior = async _ =>
        {
            await Task.Yield();
            throw new OperationCanceledException();
        };

        await Assert.ThrowsAsync<OperationCanceledException>(() => component.InvokeAsync(() => component.Instance.Reload()).WaitAsync(Timeout));
    }

    [Fact]
    public async Task CanceledLoadDoesNotChangePageAndCancelTheNextLoad()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe);
        probe.Behavior = args =>
        {
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
            return Task.CompletedTask;
        };
        await component.InvokeAsync(() => component.Instance.GoToPage(2)).WaitAsync(Timeout);
        probe.Loads.Clear();
        var firstStarted = NewSignal();
        probe.Behavior = async args =>
        {
            component.Instance.Data = Array.Empty<Row>();
            component.Instance.Count = Source.Length;
            firstStarted.TrySetResult(args);
            await Task.Delay(System.Threading.Timeout.Infinite, args.CancellationToken);
        };

        var first = component.InvokeAsync(() => component.Instance.Reload());
        await firstStarted.Task.WaitAsync(Timeout);

        var secondStarted = NewSignal();
        var secondGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        probe.Behavior = async args =>
        {
            secondStarted.TrySetResult(args);
            await secondGate.Task;
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
        };

        var second = component.InvokeAsync(() => component.Instance.Reload());
        var secondArgs = await secondStarted.Task.WaitAsync(Timeout);
        await first.WaitAsync(Timeout);

        Assert.Equal(2, probe.Loads.Count);
        Assert.False(secondArgs.CancellationToken.IsCancellationRequested);

        secondGate.SetResult();
        await second.WaitAsync(Timeout);

        Assert.Equal(2, probe.Loads.Count);
        Assert.Equal(2, component.Instance.CurrentPage);
        Assert.Equal(new[] { 5, 6 }, component.Instance.Data.Select(row => row.Id));
    }

    [Fact]
    public async Task CanceledVirtualizationRequestDoesNotCancelTheLoadDataTokenAndIsCached()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe, virtualization: true);
        var provider = component.FindComponent<Virtualize<Row>>().Instance.ItemsProvider;
        var started = NewSignal();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        probe.Behavior = async args =>
        {
            started.TrySetResult(args);
            await gate.Task.WaitAsync(args.CancellationToken);
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
        };

        using var request = new CancellationTokenSource();
        var pending = component.InvokeAsync(async () => await provider(new ItemsProviderRequest(4, 2, request.Token)));
        var args = await started.Task.WaitAsync(Timeout);
        request.Cancel();

        Assert.False(args.CancellationToken.IsCancellationRequested);
        gate.SetResult();
        var result = await pending.WaitAsync(Timeout);
        Assert.Equal(new[] { 5, 6 }, result.Items.Select(row => row.Id));

        var loads = probe.Loads.Count;
        var cached = await component.InvokeAsync(async () => await provider(new ItemsProviderRequest(4, 2, CancellationToken.None))).WaitAsync(Timeout);

        Assert.Equal(loads, probe.Loads.Count);
        Assert.Equal(new[] { 5, 6 }, cached.Items.Select(row => row.Id));
    }

    [Fact]
    public async Task LateCanceledVirtualizationLoadThatIgnoresTheTokenIsNotServedFromCache()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe, virtualization: true);
        var provider = component.FindComponent<Virtualize<Row>>().Instance.ItemsProvider;
        var started = NewSignal();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        probe.Behavior = async args =>
        {
            if (args.Skip == 2)
            {
                started.TrySetResult(args);
                await gate.Task;
            }

            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
        };

        using var request = new CancellationTokenSource();
        var canceled = component.InvokeAsync(async () => await provider(new ItemsProviderRequest(2, 2, request.Token)));
        await started.Task.WaitAsync(Timeout);
        request.Cancel();

        var newer = await component.InvokeAsync(async () => await provider(new ItemsProviderRequest(4, 2, CancellationToken.None))).WaitAsync(Timeout);
        Assert.Equal(new[] { 5, 6 }, newer.Items.Select(row => row.Id));

        gate.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceled.WaitAsync(Timeout));
        Assert.Equal(new[] { 3, 4 }, component.Instance.Data.Select(row => row.Id));

        var loads = probe.Loads.Count;
        var result = await component.InvokeAsync(async () => await provider(new ItemsProviderRequest(4, 2, CancellationToken.None))).WaitAsync(Timeout);

        Assert.Equal(loads + 1, probe.Loads.Count);
        Assert.Equal(new[] { 5, 6 }, result.Items.Select(row => row.Id));
    }

    [Fact]
    public async Task VirtualizationRequestSupersededByTheGridKeepsTheCurrentItems()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe, virtualization: true);
        var provider = component.FindComponent<Virtualize<Row>>().Instance.ItemsProvider;
        probe.Behavior = args =>
        {
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
            return Task.CompletedTask;
        };
        await component.InvokeAsync(async () => await provider(new ItemsProviderRequest(0, 2, CancellationToken.None))).WaitAsync(Timeout);
        var started = NewSignal();
        probe.Behavior = async args =>
        {
            started.TrySetResult(args);
            await Task.Delay(System.Threading.Timeout.Infinite, args.CancellationToken);
        };

        var superseded = component.InvokeAsync(async () => await provider(new ItemsProviderRequest(4, 2, CancellationToken.None)));
        await started.Task.WaitAsync(Timeout);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        probe.Behavior = async args =>
        {
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
            await gate.Task;
        };
        var newer = component.InvokeAsync(async () => await provider(new ItemsProviderRequest(2, 2, CancellationToken.None)));

        var result = await superseded.WaitAsync(Timeout);
        Assert.Equal(new[] { 1, 2 }, result.Items.Select(row => row.Id));

        gate.SetResult();
        var newerResult = await newer.WaitAsync(Timeout);
        Assert.Equal(new[] { 3, 4 }, newerResult.Items.Select(row => row.Id));
    }

    [Fact]
    public async Task RefreshDataAsyncCancellationThroughVirtualizeDoesNotFault()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe, virtualization: true);
        var started = NewSignal();
        probe.Behavior = async args =>
        {
            started.TrySetResult(args);
            await Task.Delay(System.Threading.Timeout.Infinite, args.CancellationToken);
        };

        var first = component.InvokeAsync(() => component.Instance.RefreshDataAsync());
        var firstArgs = await started.Task.WaitAsync(Timeout);
        probe.Behavior = _ => Task.CompletedTask;
        await component.InvokeAsync(() => component.Instance.RefreshDataAsync()).WaitAsync(Timeout);
        await first.WaitAsync(Timeout);

        Assert.True(firstArgs.CancellationToken.IsCancellationRequested);
        component.Render();
        Assert.False(context.Renderer.UnhandledException.IsCompleted);
    }

    [Fact]
    public async Task ExportCancellationCancelsTheChunkTokenButNotTheRestoreLoad()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe);
        using var exportCancellation = new CancellationTokenSource();
        var chunkStarted = NewSignal();
        probe.Behavior = async args =>
        {
            if (args.Top == 3)
            {
                chunkStarted.TrySetResult(args);
                await Task.Delay(System.Threading.Timeout.Infinite, args.CancellationToken);
            }
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
        };

        var export = component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions
        {
            Scope = DataGridExportScope.All,
            ChunkSize = 3,
            CancellationToken = exportCancellation.Token
        }));
        var chunkArgs = await chunkStarted.Task.WaitAsync(Timeout);

        exportCancellation.Cancel();

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => export.WaitAsync(Timeout));
        Assert.Equal(exportCancellation.Token, exception.CancellationToken);
        Assert.True(chunkArgs.CancellationToken.IsCancellationRequested);
        var restore = probe.Loads.Last();
        Assert.Equal(2, restore.Top);
        Assert.False(restore.CancellationToken.IsCancellationRequested);
        Assert.Equal(new[] { 1, 2 }, component.Instance.Data.Select(row => row.Id));
    }

    [Fact]
    public async Task DisposingTheGridDuringExportThrowsOperationCanceledException()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe);
        var chunkStarted = NewSignal();
        probe.Behavior = async args =>
        {
            chunkStarted.TrySetResult(args);
            await Task.Delay(System.Threading.Timeout.Infinite, args.CancellationToken);
        };

        var export = component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions
        {
            Scope = DataGridExportScope.All,
            ChunkSize = 3
        }));
        var chunkArgs = await chunkStarted.Task.WaitAsync(Timeout);

        context.DisposeComponents();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => export.WaitAsync(Timeout));
        Assert.True(chunkArgs.CancellationToken.IsCancellationRequested);
        Assert.Single(probe.Loads);
    }

    [Fact]
    public async Task BackToBackVirtualizedPagingReloadsDoNotNavigateBackOrCancelTheSecondLoad()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe, virtualization: true, paging: true);
        probe.Behavior = args =>
        {
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
            return Task.CompletedTask;
        };
        await component.InvokeAsync(() => component.Instance.GoToPage(2)).WaitAsync(Timeout);
        probe.Loads.Clear();
        var firstStarted = NewSignal();
        probe.Behavior = async args =>
        {
            firstStarted.TrySetResult(args);
            await Task.Delay(System.Threading.Timeout.Infinite, args.CancellationToken);
        };

        var first = component.InvokeAsync(() => component.Instance.Reload());
        var firstArgs = await firstStarted.Task.WaitAsync(Timeout);

        var secondStarted = NewSignal();
        var secondGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        probe.Behavior = async args =>
        {
            secondStarted.TrySetResult(args);
            await secondGate.Task;
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
        };
        var second = component.InvokeAsync(() => component.Instance.Reload());
        var secondArgs = await secondStarted.Task.WaitAsync(Timeout);
        await first.WaitAsync(Timeout);

        Assert.True(firstArgs.CancellationToken.IsCancellationRequested);
        Assert.False(secondArgs.CancellationToken.IsCancellationRequested);
        Assert.Equal(2, probe.Loads.Count);
        Assert.Equal(2, component.Instance.CurrentPage);

        secondGate.SetResult();
        await second.WaitAsync(Timeout);

        Assert.Equal(2, component.Instance.CurrentPage);
    }

    [Fact]
    public async Task ReloadDuringExportDoesNotLoadOrCancelTheExport()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe);
        probe.Behavior = args =>
        {
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
            return Task.CompletedTask;
        };
        await component.InvokeAsync(() => component.Instance.GoToPage(2)).WaitAsync(Timeout);
        probe.Loads.Clear();
        var chunkStarted = NewSignal();
        var chunkGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        probe.Behavior = async args =>
        {
            if (args.Top == 3)
            {
                component.Instance.Data = Array.Empty<Row>();
                chunkStarted.TrySetResult(args);
                await chunkGate.Task;
            }
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
        };

        var export = component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions
        {
            Scope = DataGridExportScope.All,
            ChunkSize = 3
        }));
        var chunkArgs = await chunkStarted.Task.WaitAsync(Timeout);

        await component.InvokeAsync(() => component.Instance.Reload()).WaitAsync(Timeout);

        Assert.Single(probe.Loads);
        Assert.False(chunkArgs.CancellationToken.IsCancellationRequested);
        Assert.Equal(2, component.Instance.CurrentPage);

        chunkGate.SetResult();
        var workbook = await export.WaitAsync(Timeout);
        Assert.Equal(Source.Length + 1, workbook.Sheets[0].RowCount);
    }

    [Fact]
    public async Task ExportThatCancelsADisplayLoadDoesNotLeaveTheGridLoading()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe);
        var displayStarted = NewSignal();
        probe.Behavior = async args =>
        {
            component.Instance.IsLoading = true;
            displayStarted.TrySetResult(args);
            await Task.Delay(System.Threading.Timeout.Infinite, args.CancellationToken);
        };

        var display = component.InvokeAsync(() => component.Instance.Reload());
        var displayArgs = await displayStarted.Task.WaitAsync(Timeout);

        probe.Behavior = args =>
        {
            component.Instance.Count = Source.Length;
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
            return Task.CompletedTask;
        };
        var workbook = await component.InvokeAsync(() => component.Instance.ToWorkbookAsync(new DataGridExcelExportOptions
        {
            Scope = DataGridExportScope.All,
            ChunkSize = 3
        })).WaitAsync(Timeout);
        await display.WaitAsync(Timeout);

        Assert.True(displayArgs.CancellationToken.IsCancellationRequested);
        Assert.Equal(Source.Length + 1, workbook.Sheets[0].RowCount);
        Assert.False(component.Instance.IsLoading);
    }

    [Fact]
    public async Task ScrollingBackToCachedItemsCancelsTheLoadInFlight()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe, virtualization: true);
        var provider = component.FindComponent<Virtualize<Row>>().Instance.ItemsProvider;
        probe.Behavior = args =>
        {
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
            return Task.CompletedTask;
        };
        await component.InvokeAsync(async () => await provider(new ItemsProviderRequest(0, 2, CancellationToken.None))).WaitAsync(Timeout);
        var started = NewSignal();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        probe.Behavior = async args =>
        {
            started.TrySetResult(args);
            await gate.Task;
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
        };

        using var request = new CancellationTokenSource();
        var away = component.InvokeAsync(async () => await provider(new ItemsProviderRequest(4, 2, request.Token)));
        var awayArgs = await started.Task.WaitAsync(Timeout);
        request.Cancel();

        var loads = probe.Loads.Count;
        var back = await component.InvokeAsync(async () => await provider(new ItemsProviderRequest(0, 2, CancellationToken.None))).WaitAsync(Timeout);
        Assert.Equal(loads, probe.Loads.Count);
        Assert.Equal(new[] { 1, 2 }, back.Items.Select(row => row.Id));
        Assert.True(awayArgs.CancellationToken.IsCancellationRequested);

        gate.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => away.WaitAsync(Timeout));

        probe.Behavior = args =>
        {
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
            return Task.CompletedTask;
        };
        var reloaded = await component.InvokeAsync(async () => await provider(new ItemsProviderRequest(0, 2, CancellationToken.None))).WaitAsync(Timeout);
        Assert.Equal(loads + 1, probe.Loads.Count);
        Assert.Equal(new[] { 1, 2 }, reloaded.Items.Select(row => row.Id));
    }

    [Fact]
    public async Task ResetLoadDataDuringAVirtualizationLoadIsNotUndoneWhenTheLoadCompletes()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe, virtualization: true);
        var provider = component.FindComponent<Virtualize<Row>>().Instance.ItemsProvider;
        var started = NewSignal();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        probe.Behavior = async args =>
        {
            started.TrySetResult(args);
            await gate.Task;
        };

        var pending = component.InvokeAsync(async () => await provider(new ItemsProviderRequest(4, 2, CancellationToken.None)));
        await started.Task.WaitAsync(Timeout);
        component.Instance.ResetLoadData();
        gate.SetResult();
        await pending.WaitAsync(Timeout);

        var loads = probe.Loads.Count;
        await component.InvokeAsync(async () => await provider(new ItemsProviderRequest(4, 2, CancellationToken.None))).WaitAsync(Timeout);
        Assert.Equal(loads + 1, probe.Loads.Count);
    }

    [Fact]
    public async Task ExportDoesNotLetTheNextVirtualizationRequestJoinTheLoadItCanceled()
    {
        using var context = CreateContext();
        var probe = new LoadProbe();
        var component = RenderGrid(context, probe, virtualization: true);
        var provider = component.FindComponent<Virtualize<Row>>().Instance.ItemsProvider;
        var started = NewSignal();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        probe.Behavior = async args =>
        {
            started.TrySetResult(args);
            await gate.Task;
        };

        var pending = component.InvokeAsync(async () => await provider(new ItemsProviderRequest(4, 2, CancellationToken.None)));
        var displayArgs = await started.Task.WaitAsync(Timeout);
        probe.Behavior = args =>
        {
            component.Instance.Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? 2).ToArray();
            return Task.CompletedTask;
        };
        await component.InvokeAsync(() => component.Instance.InvokeLoadData(0, 2, fromExport: true)).WaitAsync(Timeout);
        Assert.True(displayArgs.CancellationToken.IsCancellationRequested);

        var loads = probe.Loads.Count;
        var result = await component.InvokeAsync(async () => await provider(new ItemsProviderRequest(4, 2, CancellationToken.None))).WaitAsync(Timeout);
        Assert.Equal(loads + 1, probe.Loads.Count);
        Assert.Equal(new[] { 5, 6 }, result.Items.Select(row => row.Id));

        gate.SetResult();
        await pending.WaitAsync(Timeout);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VirtualizationWithoutInitialDataLoadsOnceWhenTheParentRerendersDuringTheLoad(bool observeToken)
    {
        using var context = CreateContext();
        var host = context.RenderComponent<VirtualizationHost>(parameters => parameters.Add(h => h.ObserveToken, observeToken));

        host.WaitForAssertion(() => Assert.True(host.Instance.Started.Task.IsCompleted), Timeout);
        host.WaitForAssertion(() => Assert.Empty(host.FindComponents<Virtualize<Row>>()), Timeout);
        host.Instance.Gate.SetResult();

        host.WaitForAssertion(() =>
        {
            Assert.NotNull(host.Instance.Data);
            Assert.Contains(host.FindAll("tbody td"), cell => cell.TextContent.Trim() == "1");
        }, Timeout);

        Assert.Equal(1, host.Instance.Loads);
        Assert.False(host.Instance.Canceled);
    }

    private sealed class VirtualizationHost : ComponentBase
    {
        [Parameter] public bool ObserveToken { get; set; }

        public IEnumerable<Row>? Data { get; private set; }
        public int Loads { get; private set; }
        public bool Canceled { get; private set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int count;

        async Task Load(LoadDataArgs args)
        {
            Loads++;
            Started.TrySetResult();
            try
            {
                await Gate.Task.WaitAsync(ObserveToken ? args.CancellationToken : CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                Canceled = true;
                throw;
            }

            Data = Source.Skip(args.Skip ?? 0).Take(args.Top ?? Source.Length).ToArray();
            count = Source.Length;
        }

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<RadzenDataGrid<Row>>(0);
            builder.AddAttribute(1, nameof(RadzenDataGrid<Row>.Data), Data);
            builder.AddAttribute(2, nameof(RadzenDataGrid<Row>.Count), count);
            builder.AddAttribute(3, nameof(RadzenDataGrid<Row>.AllowVirtualization), true);
            builder.AddAttribute(4, nameof(RadzenDataGrid<Row>.LoadData), EventCallback.Factory.Create<LoadDataArgs>(this, Load));
            builder.AddAttribute(5, nameof(RadzenDataGrid<Row>.Columns), (RenderFragment)(columns =>
            {
                columns.OpenComponent<RadzenDataGridColumn<Row>>(0);
                columns.AddAttribute(1, "Property", nameof(Row.Id));
                columns.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    private sealed class LoadProbe
    {
        public List<LoadDataArgs> Loads { get; } = new();

        public Func<LoadDataArgs, Task> Behavior { get; set; } = _ => Task.CompletedTask;

        public Task Load(LoadDataArgs args)
        {
            Loads.Add(args);
            return Behavior(args);
        }
    }

    private static TaskCompletionSource<LoadDataArgs> NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static TestContext CreateContext()
    {
        var context = new TestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.JSInterop.SetupModule("_content/Radzen.Blazor/Radzen.Blazor.js");
        return context;
    }

    private static IRenderedComponent<RadzenDataGrid<Row>> RenderGrid(TestContext context, LoadProbe probe, bool virtualization = false, bool paging = false)
    {
        return context.RenderComponent<RadzenDataGrid<Row>>(parameters =>
        {
            parameters.Add(grid => grid.Data, Source.Take(2).ToArray());
            parameters.Add(grid => grid.Count, Source.Length);
            parameters.Add(grid => grid.PageSize, 2);
            parameters.Add(grid => grid.AllowVirtualization, virtualization);
            parameters.Add(grid => grid.AllowPaging, paging || !virtualization);
            parameters.Add(grid => grid.LoadData, (Func<LoadDataArgs, Task>)probe.Load);
            parameters.Add(grid => grid.Columns, (RenderFragment)(builder =>
            {
                builder.OpenComponent<RadzenDataGridColumn<Row>>(0);
                builder.AddAttribute(1, "Property", nameof(Row.Id));
                builder.CloseComponent();
            }));
        });
    }
}
