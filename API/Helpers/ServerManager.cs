// -----------------------------------------------------------------------
// <copyright file="ServerManager.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using Avalonia.Threading;
using Okolni.Source.Query;
using Okolni.Source.Query.Responses;
using SEUtilityTools.API.Data;
using SEUtilityTools.API.Enum;
using System.Collections.Concurrent;

namespace SEUtilityTools.API.Helpers
{
    public class ServerManager
    {
        private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(10);
        private const int MaxQueryHistory = 100;
        private static readonly ConcurrentQueue<Guid> _queryOrder = new();
        public static ConcurrentDictionary<Guid, ServerData> PreviousQueries { get; } = new();
        public static event Action<ServerData>? OnSentQuery;

        public static async Task<ServerData?> QueryServerAsync(string host, int port, CancellationToken ct = default)
        {
            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(QueryTimeout);
            CancellationToken token = timeoutCts.Token;

            try
            {
                ServerData? info = await Task.Run(() => QueryBlocking(host, port), token).ConfigureAwait(false);
                if (info is null || token.IsCancellationRequested)
                    return null;

                LogManager.Info($"Successfully queried {info.Name} ({info.PlayerCount}/{info.MaxPlayers})");

                Guid id = Guid.NewGuid();
                PreviousQueries[id] = info;
                _queryOrder.Enqueue(id);

                while (PreviousQueries.Count > MaxQueryHistory)
                {
                    if (!_queryOrder.TryDequeue(out Guid oldest) || !PreviousQueries.TryRemove(oldest, out _))
                        break;
                }

                await RaiseQueriedAsync(info).ConfigureAwait(false);
                return info;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                LogManager.Warn($"Query timed out for {host}:{port} after {QueryTimeout.TotalSeconds:F0}s");
                NotificationManager.Show($"Query timed out for {host}:{port} after {QueryTimeout.TotalSeconds:F0}s", "Query Failed", NotificationSeverity.Warning, TimeSpan.FromSeconds(5));
                return null;
            }
            catch (OperationCanceledException)
            {
                LogManager.Debug($"Query cancelled for {host}:{port}");
                return null;
            }
            catch (Exception innerEx)
            {
                LogManager.Warn($"Query failed for {host}:{port} - {innerEx.Message}");
                NotificationManager.Show($"Query failed for {host}:{port} - {innerEx.Message}", "Query Failed", NotificationSeverity.Warning, TimeSpan.FromSeconds(5));

                return null;
            }
        }

        private static ServerData? QueryBlocking(string host, int port)
        {
            QueryConnection conn = new()
            {
                Host = host,
                Port = port
            };

            conn.Connect();

            InfoResponse infoResp = conn.GetInfo();
            PlayerResponse playersResp = conn.GetPlayers();

            return new()
            {
                Name = infoResp?.Name ?? string.Empty,
                PlayerCount = infoResp?.Players ?? 0,
                MaxPlayers = infoResp?.MaxPlayers ?? 0,
                Players = playersResp.Players ?? [],
                Ip = host,
                Port = port,
                PlayerResponse = playersResp ?? new(),
                InfoResponse = infoResp ?? new(),
            };
        }

        private static async Task RaiseQueriedAsync(ServerData info)
        {
            if (OnSentQuery is null)
                return;

            try
            {
                if (Dispatcher.UIThread.CheckAccess())
                {
                    OnSentQuery.Invoke(info);
                }
                else
                    await Dispatcher.UIThread.InvokeAsync(() => OnSentQuery?.Invoke(info));
            }
            catch
            {
                OnSentQuery?.Invoke(info);
            }
        }
    }
}