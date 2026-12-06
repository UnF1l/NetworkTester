using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace NetworkTester
{
    internal class Program
    {
        enum Protocol {  TCP, UDP }
        static void Send(Protocol protocol, String IP, int port, long countMin, long countMax, int lenghtMin, int lenghtMax, int pauseMin, int pauseMax)
        {
            long count = Random.Shared.NextInt64(countMin, countMax + 1);
            switch (protocol)
            {
                case Protocol.UDP:
                    {
                        IPEndPoint address = new IPEndPoint(IPAddress.Parse(IP), port);
                        using Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                        for (long i = 0; i < count; i++)
                        {
                            Thread.Sleep(Random.Shared.Next(pauseMin, pauseMax + 1));
                            socket.SendTo((new Packet(410, Random.Shared.Next(lenghtMin, lenghtMax + 1), i + 1)).ToBytes(), address);
                        }
                        socket.Shutdown(SocketShutdown.Both);
                        break;
                    }
                    

                case Protocol.TCP:
                    {
                        using Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                        socket.Connect(IPAddress.Parse(IP), port);
                        for (long i = 0; i < count; i++)
                        {
                            Thread.Sleep(Random.Shared.Next(pauseMin, pauseMax + 1));
                            socket.Send((new Packet(410, Random.Shared.Next(lenghtMin, lenghtMax + 1), i + 1)).ToBytes());
                        }
                        socket.Shutdown(SocketShutdown.Both);
                        break;
                    }
            }           
        }

        static void Receive(Protocol protocol, String IP, int port)
        {
            byte[] buffer = new byte[28];
            Packet message;
            Stopwatch stopWatch;
            switch (protocol)
            {
                case Protocol.UDP:
                    {
                        EndPoint address = new IPEndPoint(IPAddress.Any, 0);
                        using Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                        socket.Bind(new IPEndPoint(IPAddress.Parse(IP), port));
                        try
                        {
                            socket.ReceiveFrom(buffer, ref address);
                        }
                        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.MessageSize) { }
                        message = new Packet(buffer);
                        Console.WriteLine(message);
                        stopWatch = Stopwatch.StartNew();
                        while (true)
                        {
                            try
                            {
                                socket.ReceiveFrom(buffer, ref address);
                            }
                            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.MessageSize) { }
                            stopWatch.Stop();
                            Console.WriteLine(stopWatch.Elapsed.TotalMilliseconds);
                            stopWatch.Restart();
                            message = new Packet(buffer);
                            Console.WriteLine(message);
                        }
                    }

                case Protocol.TCP:
                    {
                        
                        Socket sender;
                        using Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                        socket.Bind(new IPEndPoint(IPAddress.Parse(IP), port));
                        while (true)
                        {
                            socket.Listen(1);
                            sender = socket.Accept();
                            stopWatch = Stopwatch.StartNew();
                            while (sender.Receive(buffer) != 0)
                            {
                                stopWatch.Stop();
                                Console.WriteLine(stopWatch.Elapsed.TotalMilliseconds);
                                stopWatch.Restart();
                                message = new Packet(buffer);
                                sender.Receive(new byte[message.Lenght - 28]);
                                Console.WriteLine(message);
                            }
                            stopWatch.Stop();
                        }
                    }
            }

            

        }

        private static void Main(string[] args)
        {
            Thread SenderThread = new Thread(() => { Send(Protocol.TCP,"127.0.0.1", 1111, 2, 4, 28, 40, 200, 700); });
            Thread ReceiverThread = new Thread(() => { Receive(Protocol.TCP, "127.0.0.1", 1111); });
            ReceiverThread.Start();
            SenderThread.Start();
            SenderThread.Join();
            SenderThread = new Thread(() => { Send(Protocol.TCP, "127.0.0.1", 1111, 2, 4, 28, 40, 200, 700); });
            SenderThread.Start();
            SenderThread.Join();
            ReceiverThread.Join();

        }

    }
}