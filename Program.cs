using IchigoHoshimiya;
using IchigoHoshimiya.Adapters;
using IchigoHoshimiya.BackgroundServices;
using IchigoHoshimiya.Context;
using IchigoHoshimiya.Handlers;
using IchigoHoshimiya.Helpers;
using IchigoHoshimiya.Interfaces;
using IchigoHoshimiya.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NetCord;
using NetCord.Gateway;
using NetCord.Hosting.Gateway;
using NetCord.Hosting.Services;
using NetCord.Hosting.Services.ApplicationCommands;
using NetCord.Hosting.Services.Commands;
using NetCord.Hosting.Services.ComponentInteractions;
using NetCord.Services;
using NetCord.Services.Commands;
using NetCord.Services.ComponentInteractions;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.AddSentry(options =>
{
    options.Dsn = builder.Configuration.GetValue<string>("Dsn");
    
    options.MinimumEventLevel = LogLevel.Error;
    
    options.Environment = builder.Environment.EnvironmentName;
    
    options.Release = builder.Configuration.GetValue<string>("SENTRY_RELEASE") ?? "ichigo-hoshimiya@1.0.0";
    
    options.AutoSessionTracking = true;
    
    options.Debug = builder.Environment.IsDevelopment();
});

builder.Services.Configure<AnimeThemesUpdaterSettings>(
    builder.Configuration.GetSection("AnimeThemesUpdater"));

builder.Services.Configure<GameServerSettings>(
    builder.Configuration.GetSection("GameServers"));

builder.Services.Configure<MessageLoggerSettings>(
    builder.Configuration.GetSection("MessageLogger"));

builder.Services.Configure<EnergyTrackerSettings>(
    builder.Configuration.GetSection("EnergyTracker"));

builder.Services.Configure<ActivitySignupSettings>(
    builder.Configuration.GetSection("ActivitySignup"));

builder.Services.Configure<ResourceSyncSettings>(
    builder.Configuration.GetSection("ResourceSync"));

builder.Services.AddSingleton<IGameServerService, GameServerService>();

if (!builder.Environment.IsDevelopment())
{
    builder.Services.AddHttpClient<SeasonalCalendarDbUpdateService>();
    builder.Services.AddHttpClient<RssSearcherAndPosterService>();

    builder.Services.AddHostedService<AnimeThemesDbUpdateService>();
    builder.Services.AddHostedService<SeasonalCalendarDbUpdateService>();
    builder.Services.AddHostedService<RssSearcherAndPosterService>();

    builder.Services.AddSingleton<GrassToucherReleaserService>();
    builder.Services.AddHostedService(sp => sp.GetRequiredService<GrassToucherReleaserService>());

    builder.Services.AddHostedService<EnergyRechargeService>();

    builder.Services.AddHostedService<ActivitySignupPosterService>();

    // builder.Services.AddHostedService<DanseMacabreBackgroundService>();
}

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");


builder.Services.AddDbContext<AnimethemesDbContext>(options =>
    options.UseMySQL(connectionString!));

builder.Services.AddDbContext<IchigoContext>(options =>
    options.UseMySQL(connectionString!));


builder.Services.AddTransient<IClient, RestClientAdapter>();
builder.Services.AddSingleton<IPingService, PingService>();
builder.Services.AddSingleton<ITwitterReplacementService, TwitterReplacementService>();
builder.Services.AddSingleton<IAnimethemeCache, AnimethemeCache>();
builder.Services.AddScoped<IAnimethemeService, AnimethemeService>();
builder.Services.AddScoped<ICalendarService, CalendarService>();
builder.Services.AddScoped<IRssService, RssService>();
builder.Services.AddScoped<IChooseService, ChooseService>();
builder.Services.AddScoped<ITouchGrassService, TouchGrassService>();
builder.Services.AddHttpClient<IAnilistService, AnilistService>();
builder.Services.AddSingleton<IHelpService, HelpService>();
builder.Services.AddSingleton<IHungerGamesService, HungerGamesService>();
builder.Services.AddSingleton<IEnergyTrackerCalculator, EnergyTrackerCalculator>();
builder.Services.AddSingleton<IEnergyTrackerEmbedBuilder, EnergyTrackerEmbedBuilder>();
builder.Services.AddScoped<IEnergyTrackerService, EnergyTrackerService>();
builder.Services.AddSingleton<IActivitySignupSchedule, ActivitySignupSchedule>();
builder.Services.AddSingleton<IActivitySignupMessageBuilder, ActivitySignupMessageBuilder>();
builder.Services.AddScoped<IActivitySignupService, ActivitySignupService>();
builder.Services.AddScoped<IResourceSyncService, ResourceSyncService>();

// Stays idle unless ResourceSync:ApiKey is set
builder.Services.AddHostedService<ResourceSyncServer>();

builder.Services.Configure<HostOptions>(o =>
{
    o.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore;
});


builder.Services
       .AddDiscordGateway(options =>
        {
            options.Intents = GatewayIntents.GuildMessages |
                              GatewayIntents.DirectMessages |
                              GatewayIntents.MessageContent |
                              GatewayIntents.DirectMessageReactions |
                              GatewayIntents.GuildMessageReactions;
        })
       .AddCommands<CommandContext>(options =>
        {
            // Suppress "Command not found"
            options.ResultHandler = new InlineResultHandler();
        })
       .AddApplicationCommands()
       .AddComponentInteractions<ButtonInteraction, ButtonInteractionContext>()
       .AddComponentInteractions<StringMenuInteraction, StringMenuInteractionContext>()
       .AddGatewayHandlers(typeof(Program).Assembly);

var host = builder.Build();

var colours = builder.Configuration
                     .GetSection("EmbedColours")
                     .Get<EmbedColours>();

EmbedHelper.Initialize(colours!);

// NetCord: Add commands from modules
host.AddModules(typeof(Program).Assembly);

await host.RunAsync();

file sealed class InlineResultHandler : ICommandResultHandler<CommandContext>
{
    private readonly CommandResultHandler<CommandContext> _default = new();

    public ValueTask HandleResultAsync(
        IExecutionResult result,
        CommandContext context,
        GatewayClient client,
        ILogger logger,
        IServiceProvider services)
    {
        return result is NotFoundResult
            ? ValueTask.CompletedTask
            : _default.HandleResultAsync(result, context, client, logger, services);
    }
}