namespace NetworkUptimeMonitor
{
    using System.Diagnostics;
    using System.Net.NetworkInformation;

    public class NetworkUptimeMonitorWorker : BackgroundService
    {
        private const string CSVHeader = "host, timestamp, rtt, status, failures";

        private const string RouterPingUri = "192.168.50.1"; // main router IP.

        private const string GooglePingUri = "google.se"; // external ping

        private const string LogFilePathPrefix = "network-uptime-monitor";

        private const string LogFilePathSuffix = ".txt";

        private static readonly TimeSpan LoopInterval = TimeSpan.FromSeconds(10);

        private static readonly TimeSpan MaxAllowedLoopInterval = TimeSpan.FromSeconds(2) + LoopInterval;

        private static readonly IReadOnlyList<string> PingUris = [GooglePingUri, RouterPingUri];

        private readonly ILogger<NetworkUptimeMonitorWorker> logger;

        public NetworkUptimeMonitorWorker(ILogger<NetworkUptimeMonitorWorker> logger)
        {
            ArgumentNullException.ThrowIfNull(logger);
            this.logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            this.logger.LogInformation($"Starting to ping hosts '{string.Join(", ", PingUris)}' in intervals of {LoopInterval} (time interval).");

            var logFilePath = $"./RunLogs/{LogFilePathPrefix}-{DateTimeOffset.Now.Ticks}-{LogFilePathSuffix}";

            await File.AppendAllTextAsync(logFilePath, CSVHeader, cancellationToken);

            Dictionary<string, long> maxRTTTimePerPingUri = []; // percentiles??
            Dictionary<string, long> minRTTTimePerPingUri = [];
            Dictionary<string, int> failuresPerPingUri = [];
            int suspensions = 0;

            foreach (string pingUri in PingUris)
            {
                failuresPerPingUri[pingUri] = 0;
            }


            var stopWatch = Stopwatch.StartNew();

            while (!cancellationToken.IsCancellationRequested)
            {
                TimeSpan loopTime = stopWatch.Elapsed;
                if (loopTime > MaxAllowedLoopInterval)
                {
                    ++suspensions;
                    this.logger.LogError($"Process suspended? Loop interval max allowed: {MaxAllowedLoopInterval}. Actual: {loopTime}.");
                }

                stopWatch = Stopwatch.StartNew();

                foreach (string pingUri in PingUris)
                {
                    this.logger.LogInformation($"Attempting to ping '{pingUri}'...");

                    using Ping ping = new();
                    PingReply reply = ping.Send(pingUri);

                    if (reply.Status == IPStatus.Success)
                    {
                        maxRTTTimePerPingUri.TryGetValue(pingUri, out long previousMaxRTT);
                        long maxRTTTime = Math.Max(previousMaxRTT, reply.RoundtripTime);

                        if (maxRTTTime > previousMaxRTT)
                        {
                            maxRTTTimePerPingUri[pingUri] = maxRTTTime;
                        }

                        bool hasPreviousValue = minRTTTimePerPingUri.TryGetValue(pingUri, out long previousMinRTT);
                        if (!hasPreviousValue)
                        {
                            previousMinRTT = long.MaxValue;
                        }

                        long minRTTTime = Math.Min(previousMinRTT, reply.RoundtripTime);

                        if (minRTTTime < previousMinRTT)
                        {
                            minRTTTimePerPingUri[pingUri] = minRTTTime;
                        }

                        this.logger.LogInformation($"Successfully pinged '{pingUri}', RTT: {reply.RoundtripTime} ms. Max RTT time: {maxRTTTime} ms. Min RTT time: {minRTTTime} ms. Failures (sum): {failuresPerPingUri[pingUri]}. Suspensions: {suspensions}.");
                    }
                    else
                    {
                        failuresPerPingUri[pingUri]++;
                        this.logger.LogError($"Failed to ping '{pingUri}'. Error code: {reply.Status}. RTT: {reply.RoundtripTime} ms. Failures (sum): {failuresPerPingUri[pingUri]}. Suspensions: {suspensions}.");
                    }

                    string line = $"{Environment.NewLine}{pingUri}, {DateTimeOffset.Now}, {reply.RoundtripTime} ms, {reply.Status}, {failuresPerPingUri[pingUri]}";

                    await File.AppendAllTextAsync(logFilePath, line, cancellationToken);
                }

                await Task.Delay(LoopInterval, cancellationToken);
            }
        }
    }
}
