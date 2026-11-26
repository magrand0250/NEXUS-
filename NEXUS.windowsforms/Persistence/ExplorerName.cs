namespace NEXUS.windowsforms.Persistence;

/// <summary>Normalizes an explorer profile name and enforces its SQL storage limit.</summary>
internal static class ExplorerName
{
    public const int MaximumLength = 80;
    public const string DefaultName = "Explorador";

    public static string Normalize(string? value)
    {
        var name = string.IsNullOrWhiteSpace(value) ? DefaultName : value.Trim();
        if (name.Length > MaximumLength)
            throw new ArgumentException($"El nombre del explorador no puede superar {MaximumLength} caracteres.", nameof(value));
        return name;
    }
}
