using Newtonsoft.Json;
using System;
using System.Runtime.Serialization;

namespace DOS.SDK.Build.Server.MissingProtocol
{
    [DataContract]
    internal sealed class RenameFileParams
    {
        [DataMember(Name = "files")]
        [JsonProperty(Required = Required.Always)]
        internal required FileRenameItem[] Files { get; set; }
    }

    [DataContract]
    internal sealed class FileRenameItem
    {
        [DataMember(Name = "oldUri")]
        [JsonProperty(Required = Required.Always)]
        internal required Uri OldUri { get; set; }

        [DataMember(Name = "newUri")]
        [JsonProperty(Required = Required.Always)]
        internal required Uri? NewUri { get; set; }
    }
}
