using Android.Content;
using Android.Locations;
using Android.OS;
using System.Runtime.Versioning;
using MauiLocation = Microsoft.Maui.Devices.Sensors.Location;
using NativeLocation = Android.Locations.Location;

namespace MarcaSegura.Mobile.Services;

[SupportedOSPlatform("android31.0")]
internal static class AndroidFreshLocation
{
    internal sealed record Reading(MauiLocation Point, string? Provider, long ElapsedRealtimeNanos, bool Fresh)
    {
        public TimeSpan Age => TimeSpan.FromTicks(Math.Max(0, SystemClock.ElapsedRealtimeNanos() - ElapsedRealtimeNanos) / 100);
    }

    public static async Task<Reading?> ReadAsync(double maxAccuracy, CancellationToken deadline)
    {
        var context = Android.App.Application.Context;
        if (context.GetSystemService(Context.LocationService) is not LocationManager manager)
            throw new FeatureNotSupportedException();
        if (!manager.IsLocationEnabled)
            throw new FeatureNotEnabledException();

        var providers = manager.GetProviders(true);
        var selected = providers.Where(provider => provider is LocationManager.GpsProvider or LocationManager.FusedProvider).ToArray();
        if (selected.Length == 0 && providers.Contains(LocationManager.NetworkProvider))
            selected = [LocationManager.NetworkProvider];
        if (selected.Length == 0)
            throw new FeatureNotEnabledException();

        var started = SystemClock.ElapsedRealtimeNanos();
        using var listener = new FreshLocationListener(started, maxAccuracy);
        using var builder = new LocationRequest.Builder(1000L);
        using var request = builder.SetQuality((int)LocationRequestQuality.HighAccuracy).Build();
        try
        {
            foreach (var provider in selected)
                manager.RequestLocationUpdates(provider, request, context.MainExecutor!, listener);
            return await listener.Result.Task.WaitAsync(deadline);
        }
        catch (System.OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            return listener.BestObserved;
        }
        finally
        {
            manager.RemoveUpdates(listener);
        }
    }

    private sealed class FreshLocationListener(long started, double maxAccuracy) : Java.Lang.Object, ILocationListener
    {
        public TaskCompletionSource<Reading> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Reading? BestObserved { get; private set; }

        public void OnProviderDisabled(string provider) { }
        public void OnProviderEnabled(string provider) { }
        public void OnStatusChanged(string? provider, Availability status, Bundle? extras) { }

        public void OnLocationChanged(NativeLocation location)
        {
            var point = new MauiLocation(location.Latitude, location.Longitude, DateTimeOffset.FromUnixTimeMilliseconds(location.Time))
            {
                Accuracy = location.HasAccuracy ? location.Accuracy : null,
                IsFromMockProvider = location.Mock
            };
            var reading = new Reading(point, location.Provider, location.ElapsedRealtimeNanos,
                location.ElapsedRealtimeNanos >= started);

            if (reading.Fresh && (point.IsFromMockProvider
                || point.Accuracy is >= 0 && point.Accuracy <= maxAccuracy
                && point.Latitude is >= -90 and <= 90 && point.Longitude is >= -180 and <= 180))
                Result.TrySetResult(reading);

            // For a failed acquisition, prefer reporting a recent observation over a cached one.
            if (BestObserved is null || reading.Fresh && !BestObserved.Fresh
                || reading.Fresh == BestObserved.Fresh && reading.ElapsedRealtimeNanos >= BestObserved.ElapsedRealtimeNanos)
                BestObserved = reading;
        }
    }
}
