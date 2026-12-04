using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Restaurant.Application.Common.Options;
using Restaurant.Infrastructure.Storage;

var apiRoot = args.Length > 0
    ? args[0]
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "src", "Restaurant.Api"));

var setupPath = Path.Combine(apiRoot, "HostPrintAgent", "setup", "HostPrintSetup.exe");
var payloadDir = Path.Combine(apiRoot, "HostPrintAgent", "payload");

var config = new ConfigurationBuilder()
    .SetBasePath(apiRoot)
    .AddJsonFile("appsettings.json", optional: true)
    .AddJsonFile("appsettings.Development.json", optional: true)
    .AddJsonFile("appsettings.dev.json", optional: true)
    .AddJsonFile("appsettings.local.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

var options = new GeneratedFileStorageOptions();
config.GetSection(GeneratedFileStorageOptions.SectionName).Bind(options);
var store = new HostPrintAgentBlobArtifactStore(Options.Create(options));
var count = await store.PublishTemplatesFromDiskAsync(setupPath, payloadDir);
Console.WriteLine($"Publicados {count} archivos de Host Print en Blob (host-print/templates).");
