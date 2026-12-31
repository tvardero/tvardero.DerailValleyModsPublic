using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using tvardero.DVDedicatedServer.Server.HostedServices;

var builder = new HostApplicationBuilder(args);

builder.Services.AddHostedService<InfraInitHostedService>();
builder.Services.TryAddSingleton<InfraInitHostedService>();

IHost app = builder.Build();
app.Run();