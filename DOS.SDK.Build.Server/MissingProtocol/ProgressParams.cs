using Microsoft.VisualStudio.LanguageServer.Protocol;
using Newtonsoft.Json;
using System.Runtime.Serialization;

namespace DOS.SDK.Build.Server.MissingProtocol
{
    [DataContract]
    internal class ProgressParams
    {
        [DataMember(Name = "token")]
        internal SumType<int, string> Token { get; set; }

        [DataMember(Name = "value")]
        [JsonProperty(Required = Required.Always)]
        internal SumType<WorkDoneProgressBegin, WorkDoneProgressReport, WorkDoneProgressEnd> Value { get; set; }
    }

    [DataContract]
    internal class WorkDoneProgressBegin
    {
        [DataMember(Name = "kind")]
        internal string Kind { get; } = "begin";

        [DataMember(Name = "title")]
        [JsonProperty(Required = Required.Always)]
        internal string? Title { get; set; }

        [DataMember(Name = "cancellable")]
        [JsonProperty(Required = Required.Default)]
        internal bool Cancellable { get; set; }

        [DataMember(Name = "message")]
        [JsonProperty(Required = Required.Default)]
        internal string? Message { get; set; }

        [DataMember(Name = "percentage")]
        [JsonProperty(Required = Required.Default)]
        internal uint Percentage { get; set; }
    }

    [DataContract]
    internal class WorkDoneProgressEnd
    {
        [DataMember(Name = "kind")]
        internal string Kind { get; } = "end";

        [DataMember(Name = "message")]
        [JsonProperty(Required = Required.Default)]
        internal string? Message { get; set; }
    }

    [DataContract]
    internal class WorkDoneProgressReport
    {
        [DataMember(Name = "kind")]
        internal string Kind { get; } = "report";

        [DataMember(Name = "cancellable")]
        [JsonProperty(Required = Required.Default)]
        internal bool Cancellable { get; set; }

        [DataMember(Name = "message")]
        [JsonProperty(Required = Required.Default)]
        internal string? Message { get; set; }

        [DataMember(Name = "percentage")]
        [JsonProperty(Required = Required.Default)]
        internal uint Percentage { get; set; }
    }

    [DataContract]
    internal class WorkDoneProgressCreateParams
    {
        [DataMember(Name = "token")]
        internal SumType<int, string> Token { get; set; }
    }
}
