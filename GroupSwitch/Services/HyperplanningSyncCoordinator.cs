using GroupSwitch.Api.Hyperplanning;

namespace GroupSwitch.Api.Services;

/// <summary>
/// Une seule synchronisation à la fois. Elle continue après la réponse 202 de Swagger.
/// Les erreurs sont conservées dans /synchronize/status, jamais perdues dans une tâche fire-and-forget.
/// </summary>
public sealed class HyperplanningSyncCoordinator
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<HyperplanningSyncCoordinator> _logger;
    private readonly object _gate = new();
    private bool _running;
    private DateTimeOffset? _startedAt, _finishedAt;
    private string _state = "NotStarted";
    private string? _error;
    private readonly List<HyperplanningSyncProgress> _results = [];

    public HyperplanningSyncCoordinator(IServiceScopeFactory scopes,
        IHostApplicationLifetime lifetime,
        ILogger<HyperplanningSyncCoordinator> logger)
    {
        _scopes = scopes;
        _lifetime = lifetime;
        _logger = logger;
    }

    public bool TryStart(HyperplanningSyncRequest request)
    {
        lock (_gate)
        {
            if (_running) return false;
            _running = true;
            _startedAt = DateTimeOffset.UtcNow;
            _finishedAt = null;
            _state = "Running";
            _error = null;
            _results.Clear();
        }

        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var worker = scope.ServiceProvider
                    .GetRequiredService<HyperplanningBrowserSynchronizer>();
                await worker.RunAsync(request, Update, _lifetime.ApplicationStopping);

                lock (_gate)
                    _state = _results.Any(x => !x.Imported) ? "Partial" : "Completed";
            }
            catch (OperationCanceledException) when (_lifetime.ApplicationStopping.IsCancellationRequested)
            {
                lock (_gate)
                {
                    _state = "Interrupted";
                    _error = "The API stopped during synchronization.";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Synchronisation Hyperplanning interrompue");
                lock (_gate)
                {
                    _state = "Failed";
                    _error = ex.Message;
                }
            }
            finally
            {
                lock (_gate)
                {
                    _running = false;
                    _finishedAt = DateTimeOffset.UtcNow;
                }
            }
        });
        return true;
    }

    private void Update(HyperplanningSyncProgress progress)
    {
        lock (_gate) _results.Add(progress);
    }

    public HyperplanningSyncStatus GetStatus()
    {
        lock (_gate)
            return new HyperplanningSyncStatus(
                _running, _startedAt, _finishedAt, _state,
                _results.ToArray(), _error);
    }
}
