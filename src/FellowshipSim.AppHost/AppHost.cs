var builder = DistributedApplication.CreateBuilder(args);

var engineKey = builder.AddParameter("engine-key", new GenerateParameterDefault { MinLength = 32, Special = false }, secret: true);

var engine = builder.AddDotnetProject("engine", "../FellowshipSim.EngineServer/FellowshipSim.EngineServer.csproj")
    .WithEnvironment("EngineKey", engineKey);

builder.AddDotnetProject("service", "../FellowshipSim.Service/FellowshipSim.Service.csproj")
    .WithEnvironment("EngineKey", engineKey)
    .WithReference(engine)
    .WaitFor(engine)
    .WithEndpoint("http", e =>
    {
        e.TargetHost = "simfell.dev.localhost";
        e.Port = 5000;
    })
    .WithExternalHttpEndpoints();

builder.Build().Run();