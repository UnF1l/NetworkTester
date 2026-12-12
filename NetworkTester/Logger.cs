using System;
using System.Collections.Generic;
using System.Text;

namespace NetworkTester
{
    public static class Logger
    {
        public static event Action<string>? MessageLogged;
        public static event Action<string>? StatsUpdated;
        public static event Action<string>? ErrorOccurred;   

        public static void Log(string message) => MessageLogged?.Invoke(message);

        public static void Stats(string text) => StatsUpdated?.Invoke(text);

        public static void Error(string message)
        {
            MessageLogged?.Invoke("Ошибка: " + message);
            ErrorOccurred?.Invoke(message);
        }
    }
}
