using System.IO;
using System.Reflection;

namespace FarmPlus24.Services;

public static class TextDocumentService
{
    public static string Load(string relativePath)
    {
        string name = Path.GetFileName(relativePath.Replace('\\', '/'));
        string resourceName = $"FarmPlus24.Content.{name}";
        try
        {
            using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
            if (stream is null) return "Документ недоступен.";
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch (IOException)
        {
            return "Не удалось прочитать встроенный документ.";
        }
    }
}
