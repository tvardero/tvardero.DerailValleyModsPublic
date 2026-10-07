using tvardero.DVDedicatedServer.Server.Extensions;
using tvardero.DVDedicatedServer.Server.Util;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("config.json", optional: true, reloadOnChange: true);

builder.Services.AddControllers();

var paths = new ServerPaths(builder.Environment.ContentRootPath);
builder.Services.AddSingleton(paths);

builder.ConfigureServerLogging(paths);
builder.ConfigureServerCaching();

WebApplication app = builder.Build();

app.UseAuthorization();

app.MapControllers();

app.Run();

// clear temp directory on host machine
Directory.Delete(paths.Temp, true);
