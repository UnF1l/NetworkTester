using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace NetworkTester
{
    public enum Protocol { TCP, UDP }

    public static class Tester
    {
        const int MaxPacketLength = 64 * 1024 * 1024;

        static volatile bool Stoped;              
        static volatile Socket? ActiveSocket; 
        static volatile Socket? ActiveClient;

        public static event Action? Finished; 


        public static void StartSend(Protocol protocol, String IP, int port, long countMin, long countMax, int lenghtMin, int lenghtMax, int pauseMin, int pauseMax)
        {
            Stoped = false;
            Thread SenderThread = new Thread(() =>
            {
                try { Send(protocol, IP, port, countMin, countMax, lenghtMin, lenghtMax, pauseMin, pauseMax); }
                finally { Finished?.Invoke(); }
            });
            SenderThread.IsBackground = true;
            SenderThread.Start();
        }

        public static void StartReceive(Protocol protocol, String IP, int port)
        {
            Stoped = false;
            Thread ReceiverThread = new Thread(() =>
            {
                try { Receive(protocol, IP, port); }
                finally { Finished?.Invoke(); }
            });
            ReceiverThread.IsBackground = true;
            ReceiverThread.Start();
        }

        public static void Stop()
        {
            Stoped = true;
            try { ActiveClient?.Dispose(); } catch { }
            try { ActiveSocket?.Dispose(); } catch { }
        }


        static void Send(Protocol protocol, String IP, int port, long countMin, long countMax, int lenghtMin, int lenghtMax, int pauseMin, int pauseMax)
        {
            long count = Random.Shared.NextInt64(countMin, countMax + 1);
            try
            {
                switch (protocol)
                {
                    case Protocol.UDP:
                        {
                            IPEndPoint address = new IPEndPoint(IPAddress.Parse(IP), port);
                            using Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                            ActiveSocket = socket;
                            Logger.Log($"Отправка {count} пакет(ов) на {address} (UDP)");
                            for (long i = 0; i < count && !Stoped; i++)
                            {
                                Pause(Random.Shared.Next(pauseMin, pauseMax + 1));
                                if (Stoped) break;
                                Packet packet = new(410, Random.Shared.Next(lenghtMin, lenghtMax + 1), i + 1);
                                socket.SendTo(packet.ToBytes(), address);
                                Logger.Log($"Отправлен пакет {packet}");
                            }
                            break;
                        }

                    case Protocol.TCP:
                        {
                            using Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                            ActiveSocket = socket;
                            socket.NoDelay = true;
                            Logger.Log($"Подключение к {IP}:{port} ...");
                            try
                            {
                                socket.Connect(IPAddress.Parse(IP), port);
                            }
                            catch (SocketException ex) when (!Stoped)
                            {
                                Logger.Error(ConnectErrorText(ex, IP, port));
                                return;
                            }

                            Logger.Log($"Отправка {count} пакет(ов) (TCP)");
                            for (long i = 0; i < count && !Stoped; i++)
                            {
                                Pause(Random.Shared.Next(pauseMin, pauseMax + 1));
                                if (Stoped) break;
                                Packet packet = new(410, Random.Shared.Next(lenghtMin, lenghtMax + 1), i + 1);
                                socket.Send(packet.ToBytes());
                                Logger.Log($"Отправлен пакет {packet}");
                            }
                            if (!Stoped) socket.Shutdown(SocketShutdown.Send);
                            break;
                        }
                }

                if (!Stoped) Logger.Log("Отправка завершена.");
            }
            catch (Exception ex) when (Stoped && ex is SocketException or ObjectDisposedException) { }
            catch (SocketException ex)
            {
                Logger.Error(protocol == Protocol.TCP
                    ? $"Соединение разорвано или недоступно: {ex.Message}"
                    : $"Ошибка отправки: {ex.Message}");
            }
            catch (Exception ex)
            {
                Logger.Error(ex.Message);
            }
            finally
            {
                ActiveSocket = null;
                if (Stoped) Logger.Log("Остановлено.");
            }
        }


        static void Receive(Protocol protocol, String IP, int port)
        {
            byte[] buffer = new byte[28];
            Packet message;
            Stopwatch stopWatch = new Stopwatch();
            PacketStats stats = new PacketStats();
            try
            {
                switch (protocol)
                {
                    case Protocol.UDP:
                        {
                            EndPoint address = new IPEndPoint(IPAddress.Any, 0);
                            using Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                            ActiveSocket = socket;
                            socket.Bind(new IPEndPoint(IPAddress.Parse(IP), port));
                            Logger.Log($"Прослушка UDP на {IP}:{port}...");
                            while (!Stoped)
                            {
                                int n;
                                try
                                {
                                    n = socket.ReceiveFrom(buffer, ref address);
                                }
                                catch (SocketException ex) when (ex.SocketErrorCode == SocketError.MessageSize)
                                {
                                    n = buffer.Length;
                                }
                                if (n < 28) continue;

                                double? interval = Tick(stopWatch);
                                message = new Packet(buffer);
                                Report(message, interval, stats);
                            }
                            break;
                        }

                    case Protocol.TCP:
                        {
                            using Socket socket = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                            ActiveSocket = socket;
                            socket.Bind(new IPEndPoint(IPAddress.Parse(IP), port));
                            socket.Listen(1);
                            Logger.Log($"Прослушка TCP на {IP}:{port}...");
                            while (!Stoped)
                            {
                                using Socket sender = socket.Accept();
                                ActiveClient = sender;
                                Logger.Log($"Подключился {sender.RemoteEndPoint}");
                                stopWatch.Reset();
                                try
                                {
                                    while (!Stoped && ReadExactly(sender, buffer, 28))
                                    {
                                        double? interval = Tick(stopWatch);
                                        message = new Packet(buffer);

                                        if (message.Lenght < 28 || message.Lenght > MaxPacketLength)
                                        {
                                            Logger.Error($"Получен пакет некорректной длины ({message.Lenght}), соединение закрыто.");
                                            break;
                                        }

                                        int rest = message.Lenght - 28;
                                        if (rest > 0) ReadExactly(sender, new byte[rest], rest);

                                        Report(message, interval, stats);
                                    }
                                    if (!Stoped) Logger.Log("Соединение закрыто отправителем.");
                                }
                                catch (EndOfStreamException)
                                {
                                    Logger.Log("Соединение оборвано посреди пакета.");
                                }
                                catch (SocketException ex) when (!Stoped)
                                {
                                    Logger.Log($"Соединение разорвано: {ex.Message}");
                                }
                                finally
                                {
                                    ActiveClient = null;
                                    stopWatch.Reset();
                                    if (stats.Received > 0)
                                    {
                                        Logger.Log("Итог:\n" + stats);
                                        stats = new PacketStats();
                                    }
                                }
                            }
                            break;
                        }
                }
            }
            catch (Exception ex) when (Stoped && ex is SocketException or ObjectDisposedException) { }
            catch (SocketException ex)
            {
                Logger.Error(BindErrorText(ex, IP, port));
            }
            catch (Exception ex)
            {
                Logger.Error(ex.Message);
            }
            finally
            {
                ActiveClient = null;
                ActiveSocket = null;
                if (stats.Received > 0) Logger.Log("Итог:\n" + stats);
                if (Stoped) Logger.Log("Остановлено.");
            }
        }

        static void Pause(int ms)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (!Stoped && sw.ElapsedMilliseconds < ms)
                Thread.Sleep((int)Math.Max(1, Math.Min(10, ms - sw.ElapsedMilliseconds)));
        }

        static double? Tick(Stopwatch stopWatch)
        {
            if (!stopWatch.IsRunning)
            {
                stopWatch.Restart();
                return null;
            }
            double ms = stopWatch.Elapsed.TotalMilliseconds;
            stopWatch.Restart();
            return ms;
        }

        static void Report(Packet message, double? interval, PacketStats stats)
        {
            stats.Add(message.Counter, message.Lenght);
            if (interval is not null) stats.AddInterval(interval.Value);
            Logger.Log($"{(interval is null ? "—" : $"{interval.Value:F1} мс")}  {message}");
            Logger.Stats(stats.ToString());
        }

        static bool ReadExactly(Socket s, byte[] buf, int count)
        {
            int off = 0;
            while (off < count)
            {
                int n = s.Receive(buf, off, count - off, SocketFlags.None);
                if (n == 0)
                {
                    if (off == 0) return false;
                    throw new EndOfStreamException();
                }
                off += n;
            }
            return true;
        }

        static string ConnectErrorText(SocketException ex, String IP, int port) => ex.SocketErrorCode switch
        {
            SocketError.ConnectionRefused => $"Не удалось подключиться к {IP}:{port}: порт закрыт или на нём нет приёмника.",
            SocketError.TimedOut => $"Не удалось подключиться к {IP}:{port}: превышено время ожидания.",
            SocketError.HostUnreachable or SocketError.NetworkUnreachable or SocketError.HostDown
                => $"Не удалось подключиться к {IP}:{port}: узел недоступен.",
            _ => $"Не удалось подключиться к {IP}:{port}: {ex.Message}"
        };

        static string BindErrorText(SocketException ex, String IP, int port) => ex.SocketErrorCode switch
        {
            SocketError.AddressAlreadyInUse => $"Порт {port} уже занят другой программой.",
            SocketError.AddressNotAvailable => $"Адрес {IP} не принадлежит этому компьютеру.",
            SocketError.AccessDenied => $"Нет прав на использование порта {port}.",
            _ => $"Ошибка приёма: {ex.Message}"
        };
    }
}
