using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Conversions communes aux repositories du module matchs.
/// Les dates sont stockées en UTC au format ISO 8601 ("O") afin que le tri
/// textuel de SQLite corresponde à l'ordre chronologique.
/// </summary>
internal static class MatchSqliteValues
{
    public static string Id(Guid id) => id.ToString("D");

    public static object Id(Guid? id) => id.HasValue ? id.Value.ToString("D") : DBNull.Value;

    public static string Date(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    public static string Date(DateOnly value) =>
        value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static object NullableValue<T>(T? value) where T : struct =>
        value.HasValue ? value.Value : DBNull.Value;

    public static Guid ReadGuid(SqliteDataReader reader, int ordinal) =>
        Guid.Parse(reader.GetString(ordinal));

    public static Guid? ReadNullableGuid(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : Guid.Parse(reader.GetString(ordinal));

    public static DateTimeOffset ReadDate(SqliteDataReader reader, int ordinal) =>
        DateTimeOffset.Parse(
            reader.GetString(ordinal),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind);

    public static DateOnly ReadDateOnly(SqliteDataReader reader, int ordinal) =>
        DateOnly.ParseExact(reader.GetString(ordinal), "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static int? ReadNullableInt(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);

    public static double? ReadNullableDouble(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetDouble(ordinal);

    public static bool? ReadNullableBool(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal) != 0;

    public static TEnum ReadEnum<TEnum>(SqliteDataReader reader, int ordinal)
        where TEnum : struct, Enum
    {
        int raw = reader.GetInt32(ordinal);
        var value = (TEnum)Enum.ToObject(typeof(TEnum), raw);
        if (!Enum.IsDefined(value))
            throw new InvalidOperationException($"Valeur {raw} inconnue pour {typeof(TEnum).Name} dans la base.");
        return value;
    }

    public static TEnum? ReadNullableEnum<TEnum>(SqliteDataReader reader, int ordinal)
        where TEnum : struct, Enum =>
        reader.IsDBNull(ordinal) ? null : ReadEnum<TEnum>(reader, ordinal);

    public static object EnumValue<TEnum>(TEnum? value) where TEnum : struct, Enum =>
        value.HasValue ? Convert.ToInt32(value.Value) : DBNull.Value;

    public static void RequireId(Guid id, string label)
    {
        if (id == Guid.Empty)
            throw new ArgumentException($"L'identifiant {label} est invalide.");
    }

    public static string EscapeLike(string value) =>
        value.Trim()
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
