using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace FlubuCore.Infrastructure
{
    /// <summary>
    /// Colors console text with 24-bit ANSI escape codes (what the Pastel package did before FlubuCore dropped it).
    /// Coloring is off when the NO_COLOR environment variable is set (https://no-color.org).
    /// </summary>
    internal static class ConsoleColorExtensions
    {
        private const int StdOutputHandle = -11;

        private const uint EnableVirtualTerminalProcessing = 0x0004;

        private static readonly bool _enabled = InitializeColorOutput();

        /// <summary>
        /// Wraps <paramref name="text"/> in the escape codes for <paramref name="color"/>.
        /// </summary>
        public static string WithColor(this string text, Color color)
        {
            if (!_enabled || string.IsNullOrEmpty(text))
            {
                return text;
            }

            return $"\u001b[38;2;{color.R};{color.G};{color.B}m{text}\u001b[0m";
        }

        private static bool InitializeColorOutput()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR")))
            {
                return false;
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                EnableWindowsVirtualTerminalProcessing();
            }

            return true;
        }

        /// <summary>
        /// The classic Windows console only interprets ANSI escape codes with virtual terminal processing on.
        /// Best effort: without a console (output redirected) there is nothing to enable.
        /// </summary>
        private static void EnableWindowsVirtualTerminalProcessing()
        {
            try
            {
                var handle = GetStdHandle(StdOutputHandle);
                if (GetConsoleMode(handle, out var mode))
                {
                    SetConsoleMode(handle, mode | EnableVirtualTerminalProcessing);
                }
            }
            catch (Exception)
            {
                // Not a Windows console host (or no kernel32): leave the console as it is.
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int nStdHandle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);
    }
}
