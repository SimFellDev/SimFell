using System.Text.Json;
using System.Text.Json.Serialization;
using FellowshipSim.ReportContracts;

namespace FellowshipSim.ReportsService;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ApiRequest))]
[JsonSerializable(typeof(ApiResponse))]
[JsonSerializable(typeof(ErrorAnswer))]
[JsonSerializable(typeof(IdAnswer))]
[JsonSerializable(typeof(RequestLog))]
[JsonSerializable(typeof(OnlineReportList<JsonElement>))]
[JsonSerializable(typeof(OnlineReportEdit))]
[JsonSerializable(typeof(FellowshipLogsUsers.UserQuery))]
[JsonSerializable(typeof(FellowshipLogsUsers.Answer))]
[JsonSerializable(typeof(SwitchEvent))]
[JsonSerializable(typeof(SwitchAnswer))]
[JsonSerializable(typeof(SwitchLog))]
public sealed partial class ServiceJson : JsonSerializerContext;
