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

while (true)
{
    var socket = await server.AcceptSocketAsync(); // wait for client
    Console.WriteLine("Client connected.");

    // Run each connection in parallel
    _ = ProcessRequestAsyc(socket);
}

async Task ProcessRequestAsyc(Socket socket)
{
    try
    {
        var buffer = new byte[1024];
        var bytesRead = await socket.ReceiveAsync(buffer); // receive request

        var request = Encoding.UTF8.GetString(buffer, 0, bytesRead);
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
            BuildHttpResponse(200, "Ok", "text/plain", userAgentContent) :
            BuildHttpResponse(404, "Not Found", string.Empty, string.Empty);

        await socket.SendAsync(response, SocketFlags.None); // send response
        Console.WriteLine("Response sent.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error: {ex.Message}");
    }
    finally
    {
        socket.Shutdown(SocketShutdown.Both);
        socket.Close();
        Console.WriteLine("Client disconnected.");
    }
}


string GetBodyFromRequestString(string input, string stringToRemove)
{
    return input.StartsWith(stringToRemove, StringComparison.InvariantCultureIgnoreCase) ? input[stringToRemove.Length..] : input;
}

byte[] BuildHttpResponse(int statusCode, string status, string contentType, string content)
{
    return statusCode == 200 ?
        Encoding.UTF8.GetBytes($"HTTP/1.1 {statusCode} {status}\r\nContent-Type: {contentType}\r\nContent-Length: {content.Length}\r\n\r\n{content}") :
        Encoding.UTF8.GetBytes($"HTTP/1.1 {statusCode} {status}\r\n\r\n");
}