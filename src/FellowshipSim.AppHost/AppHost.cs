var builder = DistributedApplication.CreateBuilder(args);

const int EngineKeyMinimumLength = 32;
const int ServicePort = 5000;

var engineKey = builder.AddParameter("engine-key", new GenerateParameterDefault { MinLength = EngineKeyMinimumLength, Special = false }, secret: true);

var engine = builder.AddDotnetProject("engine", "../FellowshipSim.EngineServer/FellowshipSim.EngineServer.csproj")
    .WithEnvironment("EngineKey", engineKey);

builder.AddDotnetProject("service", "../FellowshipSim.Service/FellowshipSim.Service.csproj")
    .WithEnvironment("EngineKey", engineKey)
    .WithReference(engine)
    .WaitFor(engine)
    .WithEndpoint("http", e =>
    {
        e.TargetHost = "simfell.dev.localhost";
        e.Port = ServicePort;
    })
    .WithExternalHttpEndpoints();

builder.Build().Run();