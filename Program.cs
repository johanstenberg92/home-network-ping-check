namespace NetworkUptimeMonitor
{
    public class Program
    {
        public static void Main(string[] args)
        {
            // A lot of basic setup is done by the Host.CreateApplicationBuilder method.
            var builder = Host.CreateApplicationBuilder(args);
            builder.Services.AddHostedService<NetworkUptimeMonitorWorker>();

            builder.Services.AddLogging(loggingBuilder =>
            {
                loggingBuilder.AddSimpleConsole(options =>
                {
                    options.SingleLine = true;
                    options.TimestampFormat = "HH:mm:ss ";
                });
            });

            var host = builder.Build();
            host.Run();
        }
    }
}
