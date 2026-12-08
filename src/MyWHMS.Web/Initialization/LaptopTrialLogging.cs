using System.IO;
using System.Text;

namespace MyWHMS;

internal static class LaptopTrialLogging
{
    public static void RedirectConsole(string directory)
    {
        Console.SetOut(new TrialLog(Path.Combine(directory, "application.log")));
        Console.SetError(new TrialLog(Path.Combine(directory, "application-error.log")));
    }

    private sealed class TrialLog(string path) : TextWriter
    {
        private const int MaxLength = 2 * 1024 * 1024;
        private readonly StreamWriter writer = new(new FileStream(path, FileMode.Create,
            FileAccess.Write, FileShare.ReadWrite), Encoding.UTF8) { AutoFlush = true };

        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(string value)
        {
            if (value is null)
                return;
            if (writer.BaseStream.Length + Encoding.GetMaxByteCount(value.Length) > MaxLength)
            {
                writer.BaseStream.SetLength(0);
                writer.BaseStream.Position = 0;
            }
            writer.Write(value);
        }

        public override void Write(char value) => Write(value.ToString());

        public override void WriteLine(string value) => Write(value + NewLine);
    }
}
