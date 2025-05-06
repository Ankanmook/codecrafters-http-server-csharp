using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// You can use print statements as follows for debugging, they'll be visible when running tests.
Console.WriteLine("Logs from your program will appear here!");

TcpListener server = new(IPAddress.Any, 4221);
server.Start();

while(true)
{
    var socket = await server.AcceptSocketAsync(); // wait for client
    Console.WriteLine("Client connected.");

    _ = ProcessRequestAsyc(socket);
}

void ProcessRequestAsyc(Socket socket)
{
    var buffer = new byte[1024];
    var byteRead = socket.Receive(buffer); // receive request
    var request = Encoding.UTF8.GetString(buffer, 0, byteRead);
    Console.WriteLine("Request received.");

    var lines = request.Split("\r\n");
    var line = lines.First();
    var userAgent = lines.FirstOrDefault(l => l.StartsWith("User-Agent:"));

    var isEcho = line.StartsWith("GET /echo/");
    var isUserAgent = line.StartsWith("GET /user-agent");
    var isRoot = line.StartsWith("GET / ") || line.StartsWith("GET /HTTP");

    var userAgentContent = isEcho ? GetBodyFromRequestString(line, "GET /echo/").Split(" ")[0] :
     isUserAgent && userAgent != null ? GetBodyFromRequestString(userAgent, "User-Agent: ") :
     string.Empty;


    var response = isEcho || isUserAgent || isRoot ?
        Encoding.UTF8.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {userAgentContent.Length}\r\n\r\n{userAgentContent}") :
        Encoding.UTF8.GetBytes("HTTP/1.1 404 Not Found\r\n\r\n");

    socket.Send(response); // send response
    Console.WriteLine("Response sent.");
}


Socket ProcessRequest(TcpListener server)
{
    var socket = server.AcceptSocket(); // wait for client
    Console.WriteLine("Client connected.");

    var buffer = new byte[1024];
    var byteRead = socket.Receive(buffer); // receive request
    var request = Encoding.UTF8.GetString(buffer, 0, byteRead);
    Console.WriteLine("Request received.");

    var lines = request.Split("\r\n");
    var line = lines.First();
    var userAgent = lines.FirstOrDefault(l => l.StartsWith("User-Agent:"));

    var isEcho = line.StartsWith("GET /echo/");
    var isUserAgent = line.StartsWith("GET /user-agent");
    var isRoot = line.StartsWith("GET / ") || line.StartsWith("GET /HTTP");

    var userAgentContent = isEcho ? GetBodyFromRequestString(line, "GET /echo/").Split(" ")[0] :
     isUserAgent && userAgent != null ? GetBodyFromRequestString(userAgent, "User-Agent: ") :
     string.Empty;


    var response = isEcho || isUserAgent || isRoot ?
        Encoding.UTF8.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {userAgentContent.Length}\r\n\r\n{userAgentContent}") :
        Encoding.UTF8.GetBytes("HTTP/1.1 404 Not Found\r\n\r\n");

    socket.Send(response); // send response
    Console.WriteLine("Response sent.");
    return socket;
}

string GetBodyFromRequestString(string input, string stringToRemove)
{
    return input.ToLowerInvariant().StartsWith(stringToRemove.ToLowerInvariant()) ? input[stringToRemove.Length..] : input;
}

