using Asistencia.Domain;
using MarcaSegura.Mobile.Services;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MarcaSegura.Mobile.Tests;

public sealed partial class ViewModelTests
{
    [Fact]
    public async Task D10_08_KnownInactiveSiteBlocksPreparationBeforeGps()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        await scenario.State.SaveAsync(new Session(ValidLogin, Profile with { SitioAsignado = Site with { Activo = false } }));
        var calls = 0;
        var offline = new ConnectivityStub(NetworkAccess.None);
        var model = new ViewModels.HomeModel(scenario.State, scenario.Store,
            new AttendanceSync(scenario.Client, scenario.Store, scenario.State, offline),
            new CaptureStub(_ => { calls++; throw new InvalidOperationException(); }),
            new Navigation(scenario.State), new AttendanceNotifications());
        await model.LocateCommand.ExecuteAsync(null);
        Assert.False(model.CanMark);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task D02_01_04_HistoryFiltersOwnRowsAndClearsFilters()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        var other = scenario.Mark with { Id = Guid.NewGuid(), Observacion = "Registro de otra cuenta" };
        await scenario.Store.AddAsync(Profile.Id + 1, scenario.Request with { Id = other.Id }, other);
        var older = scenario.Mark with { Id = Guid.NewGuid(), FechaHoraDispositivo = scenario.Mark.FechaHoraDispositivo.AddDays(-7) };
        await scenario.Store.AddAsync(Profile.Id, scenario.Request with { Id = older.Id }, older);
        var history = scenario.History();
        await history.RefreshAfterSyncAsync("");
        Assert.Equal(scenario.Mark.Id, Assert.Single(Assert.Single(history.Days).Items).Mark.Id);
        history.Search = "otra cuenta";
        Assert.True(history.IsEmpty);
        history.Search = "sintética";
        Assert.False(history.IsEmpty);
        history.SelectedType = "Salida";
        Assert.True(history.IsEmpty);
        history.SelectedType = "Entrada";
        history.SelectedStatus = "Sincronizadas";
        Assert.True(history.IsEmpty);
        history.SelectedStatus = "Pendientes";
        Assert.False(history.IsEmpty);
        await history.PreviousCommand.ExecuteAsync(null);
        Assert.Equal(older.Id, Assert.Single(Assert.Single(history.Days).Items).Mark.Id);
        history.ClearFiltersCommand.Execute(null);
        Assert.Equal("Resultados: 1", history.ResultCount);
        Assert.Equal(scenario.Mark.Id, Assert.Single(Assert.Single(history.Days).Items).Mark.Id);
    }

    [Fact]
    public async Task D02_05_06_16_EditOnlyObservationAndReopen()
    {
        await using var scenario = await EvidenceScenario.CreateAsync(onDisk: true);
        await scenario.Store.EditObservationAsync(Profile.Id, scenario.Mark.Id, "  Observación actualizada  ", () => true);
        await scenario.ReopenAsync();
        var row = await scenario.ReadAsync();
        Assert.Equal(scenario.Mark with { Observacion = "Observación actualizada" }, row.Mark);
        Assert.Equal(scenario.Request with { Observacion = "Observación actualizada" },
            JsonSerializer.Deserialize<Asistencia.Application.CrearMarcacionRequest>(row.Payload!, ApiClient.Json));
        Assert.Equal(Profile.Id, row.OwnerId);
        Assert.Equal(EstadoSync.PendienteCrear, row.EstadoSync);
        Assert.True(row.CanEdit);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task D02_07_InvalidObservationLeavesEvidenceIntact(bool tooLong)
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => scenario.Store.EditObservationAsync(
            Profile.Id, scenario.Mark.Id, tooLong ? new string('x', 301) : " ", () => true));
        await scenario.AssertEvidenceAsync(EstadoSync.PendienteCrear, null);
    }

    [Fact]
    public async Task D02_08_11_SyncedRowsAreImmutable()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        scenario.Lookup = () => Json(scenario.Detail(Profile.Id));
        await scenario.RunAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Store.EditObservationAsync(Profile.Id, scenario.Mark.Id, "Nueva", () => true));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Store.DiscardAsync(Profile.Id, scenario.Mark.Id, () => true));
        Assert.Equal(EstadoSync.Sincronizado, (await scenario.ReadAsync()).EstadoSync);
    }

    [Fact]
    public async Task D02_09_10_ConfirmOrCancelDiscardWithoutRemoteCall()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        var history = scenario.History();
        await history.RefreshAfterSyncAsync("");
        history.OpenDetailCommand.Execute(Assert.Single(Assert.Single(history.Days).Items));
        await history.DiscardSelectedAsync(() => Task.FromResult(false));
        await scenario.AssertEvidenceAsync(EstadoSync.PendienteCrear, null);
        await history.DiscardSelectedAsync(() => Task.FromResult(true));
        Assert.Empty(await scenario.Store.ReadAsync(Profile.Id));
        Assert.Equal(0, scenario.Posts);
        Assert.True(history.IsEmpty);
    }

    [Fact]
    public async Task D02_12_DiscardCannotLeaveAnUnpairedExit()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        var exit = scenario.Mark with { Id = Guid.NewGuid(), Tipo = TipoMarcacion.Salida,
            FechaHoraDispositivo = scenario.Mark.FechaHoraDispositivo.AddTicks(1) };
        await scenario.Store.AddAsync(Profile.Id, scenario.Request with { Id = exit.Id,
            Tipo = exit.Tipo, FechaHoraDispositivo = exit.FechaHoraDispositivo }, exit);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Store.DiscardAsync(Profile.Id, scenario.Mark.Id, () => true));
        Assert.Equal(2, (await scenario.Store.ReadAsync(Profile.Id)).Count);
    }

    [Fact]
    public async Task D02_13_14_20_PostUsesLatestEditAndBlocksOtherWrites()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        var postEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        const string updated = "Texto antes del envío";
        await scenario.Store.EditObservationAsync(Profile.Id, scenario.Mark.Id, updated, () => true);
        scenario.SendMark = async request =>
        {
            postEntered.SetResult();
            await release.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var payload = await request.Content!.ReadFromJsonAsync<Asistencia.Application.CrearMarcacionRequest>(ApiClient.Json);
            Assert.Equal(scenario.Request with { Observacion = updated }, payload);
            var response = Json(scenario.Detail(Profile.Id) with { Observacion = updated });
            response.StatusCode = HttpStatusCode.Created;
            return response;
        };
        var sending = scenario.RunAsync();
        try
        {
            await postEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                scenario.Store.EditObservationAsync(Profile.Id, scenario.Mark.Id, "Otra", () => true));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                scenario.Store.DiscardAsync(Profile.Id, scenario.Mark.Id, () => true));
        }
        finally
        {
            release.TrySetResult();
            await sending;
        }
        Assert.Equal(EstadoSync.Sincronizado, (await scenario.ReadAsync()).EstadoSync);
        Assert.Equal(updated, (await scenario.ReadAsync()).Mark.Observacion);
        Assert.Equal(1, scenario.Posts);
    }

    [Fact]
    public async Task D02_15_SessionChangeWhileConfirmingDoesNotDiscard()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        var history = scenario.History();
        await history.RefreshAfterSyncAsync("");
        history.OpenDetailCommand.Execute(Assert.Single(Assert.Single(history.Days).Items));
        await history.DiscardSelectedAsync(async () =>
        {
            await scenario.State.SaveAsync(new Session(ValidLogin with { Token = "otro" }, Profile with { Id = Profile.Id + 1 }));
            return true;
        });
        await scenario.AssertEvidenceAsync(EstadoSync.PendienteCrear, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Store.EditObservationAsync(Profile.Id + 1, scenario.Mark.Id, "Otro", () => true));
    }

    [Fact]
    public async Task D02_LegacyPendingWithoutProofCannotBeEditedButStillReconciles()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        await scenario.RemoveNeverSentProofAsync();
        Assert.False((await scenario.ReadAsync()).CanEdit);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Store.EditObservationAsync(Profile.Id, scenario.Mark.Id, "Otra", () => true));
        scenario.Lookup = () => Json(scenario.Detail(Profile.Id));
        await scenario.RunAsync();
        Assert.Equal(EstadoSync.Sincronizado, (await scenario.ReadAsync()).EstadoSync);
    }

    [Fact]
    public async Task D02_StaleRejectionCannotOverwriteAConfirmedRow()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        var old = await scenario.ReadAsync();
        scenario.Lookup = () => Json(scenario.Detail(Profile.Id));
        await scenario.RunAsync();
        Assert.False(await scenario.Store.RejectAsync(old, "Resultado tardío", preservePayload: true));
        Assert.Equal(EstadoSync.Sincronizado, (await scenario.ReadAsync()).EstadoSync);
    }

    [Fact]
    public async Task D02_17_18_LostResponsePreventsEditingAfterRestartAndReconciles()
    {
        await using var scenario = await EvidenceScenario.CreateAsync(onDisk: true);
        scenario.SendMark = _ => throw new HttpRequestException("Respuesta perdida");
        await scenario.RunAsync();
        await scenario.ReopenAsync();
        await scenario.AssertEvidenceAsync(EstadoSync.PendienteCrear, null);
        Assert.False((await scenario.ReadAsync()).CanEdit);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Store.DiscardAsync(Profile.Id, scenario.Mark.Id, () => true));
        var restarted = new AttendanceSync(scenario.Client, scenario.Store, scenario.State,
            new ConnectivityStub(NetworkAccess.Internet));
        scenario.SendMark = null;
        scenario.Lookup = () => Json(scenario.Detail(Profile.Id));
        await restarted.RunAsync();
        Assert.Equal(EstadoSync.Sincronizado, (await scenario.ReadAsync()).EstadoSync);
        Assert.Equal(2, scenario.Posts);
    }
}
