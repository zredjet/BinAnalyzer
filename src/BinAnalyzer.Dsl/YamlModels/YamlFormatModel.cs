using YamlDotNet.Serialization;

namespace BinAnalyzer.Dsl.YamlModels;

public sealed class YamlFormatModel
{
    [YamlMember(Alias = "name")]
    public string Name { get; set; } = "";

    [YamlMember(Alias = "endianness")]
    public string? Endianness { get; set; }

    [YamlMember(Alias = "imports")]
    public List<YamlImportModel>? Imports { get; set; }

    [YamlMember(Alias = "enums")]
    public Dictionary<string, List<YamlEnumEntry>>? Enums { get; set; }

    [YamlMember(Alias = "flags")]
    public Dictionary<string, YamlFlagsModel>? Flags { get; set; }

    [YamlMember(Alias = "structs")]
    public Dictionary<string, YamlStructModel> Structs { get; set; } = new();

    [YamlMember(Alias = "root")]
    public string Root { get; set; } = "";

    /// <summary>このファイル（とマージ済みのインポート先）の未知キー。ローダーが走査して入れる（REQ-184）。</summary>
    [YamlIgnore]
    public List<Core.Models.DslUnknownKey> UnknownKeys { get; set; } = new();
}

public sealed class YamlImportModel
{
    [YamlMember(Alias = "path")]
    public string Path { get; set; } = "";
}

public sealed class YamlEnumEntry
{
    /// <summary>値のリテラル（10 進・<c>0x</c> の 16 進。2^64 - 1 まで書けるよう文字列で受け、IR に変換するときに読む。REQ-201）。</summary>
    [YamlMember(Alias = "value")]
    public string Value { get; set; } = "";

    [YamlMember(Alias = "label")]
    public string Label { get; set; } = "";

    [YamlMember(Alias = "description")]
    public string? Description { get; set; }
}

public sealed class YamlFlagsModel
{
    [YamlMember(Alias = "bit_size")]
    public int BitSize { get; set; }

    [YamlMember(Alias = "fields")]
    public List<YamlFlagFieldModel> Fields { get; set; } = new();
}

public sealed class YamlFlagFieldModel
{
    [YamlMember(Alias = "name")]
    public string Name { get; set; } = "";

    [YamlMember(Alias = "bit")]
    public int Bit { get; set; }

    [YamlMember(Alias = "bit_size")]
    public int BitSize { get; set; } = 1;

    [YamlMember(Alias = "set")]
    public string? Set { get; set; }

    [YamlMember(Alias = "clear")]
    public string? Clear { get; set; }
}

public sealed class YamlFieldModel
{
    /// <summary>定義元 YAML でこのフィールドのマッピングが始まる行（1 始まり）。<see cref="StructNodeDeserializer"/> が設定する。</summary>
    [YamlIgnore]
    public int? SourceLine { get; set; }

    /// <summary>定義元 YAML の識別子。<see cref="YamlFormatLoader"/> がファイルごとに設定する。</summary>
    [YamlIgnore]
    public string? SourceFile { get; set; }

    [YamlMember(Alias = "name")]
    public string Name { get; set; } = "";

    [YamlMember(Alias = "type")]
    public string Type { get; set; } = "";

    [YamlMember(Alias = "size")]
    public string? Size { get; set; }

    [YamlMember(Alias = "enum")]
    public string? Enum { get; set; }

    [YamlMember(Alias = "flags")]
    public string? Flags { get; set; }

    [YamlMember(Alias = "struct")]
    public string? Struct { get; set; }

    [YamlMember(Alias = "repeat")]
    public string? Repeat { get; set; }

    [YamlMember(Alias = "repeat_count")]
    public string? RepeatCount { get; set; }

    [YamlMember(Alias = "repeat_until")]
    public string? RepeatUntil { get; set; }

    [YamlMember(Alias = "repeat_while")]
    public string? RepeatWhile { get; set; }

    [YamlMember(Alias = "length_prefix_size")]
    public int? LengthPrefixSize { get; set; }

    [YamlMember(Alias = "switch_on")]
    public string? SwitchOn { get; set; }

    [YamlMember(Alias = "cases")]
    public Dictionary<string, string>? Cases { get; set; }

    [YamlMember(Alias = "default")]
    public string? Default { get; set; }

    [YamlMember(Alias = "fields")]
    public List<YamlBitfieldEntryModel>? BitfieldFields { get; set; }

    [YamlMember(Alias = "if")]
    public string? If { get; set; }

    [YamlMember(Alias = "checksum")]
    public YamlChecksumModel? Checksum { get; set; }

    [YamlMember(Alias = "expected")]
    public List<int>? Expected { get; set; }

    [YamlMember(Alias = "description")]
    public string? Description { get; set; }

    [YamlMember(Alias = "align")]
    public int? Align { get; set; }

    [YamlMember(Alias = "padding")]
    public bool? Padding { get; set; }

    [YamlMember(Alias = "element_size")]
    public string? ElementSize { get; set; }

    [YamlMember(Alias = "value")]
    public string? Value { get; set; }

    [YamlMember(Alias = "seek")]
    public string? Seek { get; set; }

    [YamlMember(Alias = "seek_restore")]
    public bool? SeekRestore { get; set; }

    [YamlMember(Alias = "seek_base")]
    public string? SeekBase { get; set; }

    [YamlMember(Alias = "endianness")]
    public string? Endianness { get; set; }

    [YamlMember(Alias = "validate")]
    public string? Validate { get; set; }

    [YamlMember(Alias = "string_table")]
    public string? StringTable { get; set; }

    [YamlMember(Alias = "diff_key")]
    public object? DiffKey { get; set; }

    [YamlMember(Alias = "state")]
    public string? State { get; set; }

    [YamlMember(Alias = "state_if")]
    public string? StateIf { get; set; }

    [YamlMember(Alias = "state_default")]
    public long? StateDefault { get; set; }

    [YamlMember(Alias = "repeat_max")]
    public string? RepeatMax { get; set; }

    [YamlMember(Alias = "repeat_error_limit")]
    public string? RepeatErrorLimit { get; set; }
}

public sealed class YamlChecksumModel
{
    [YamlMember(Alias = "algorithm")]
    public string Algorithm { get; set; } = "";

    [YamlMember(Alias = "fields")]
    public List<string> Fields { get; set; } = new();

    [YamlMember(Alias = "range")]
    public YamlChecksumRangeModel? Range { get; set; }

    [YamlMember(Alias = "ranges")]
    public List<YamlChecksumRangeModel>? Ranges { get; set; }

    [YamlMember(Alias = "exclude_self")]
    public bool? ExcludeSelf { get; set; }
}

public sealed class YamlChecksumRangeModel
{
    [YamlMember(Alias = "offset")]
    public string Offset { get; set; } = "";

    [YamlMember(Alias = "size")]
    public string Size { get; set; } = "";
}

public sealed class YamlBitfieldEntryModel
{
    [YamlMember(Alias = "name")]
    public string Name { get; set; } = "";

    [YamlMember(Alias = "bits")]
    public string Bits { get; set; } = "";

    [YamlMember(Alias = "enum")]
    public string? Enum { get; set; }

    [YamlMember(Alias = "description")]
    public string? Description { get; set; }
}
