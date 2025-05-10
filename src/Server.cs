using System.Net;
using System.Net.Mime;
using System.Net.Sockets;
using System.Text;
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
        var requestLine = lines.FirstOrDefault() ?? string.Empty;
        var userAgentHeader = lines.FirstOrDefault(l => l.StartsWith("User-Agent:")) ?? string.Empty;

        var content = ExtractContent(requestLine, userAgentHeader, out string contentType);
        var response = await BuildHttpResponseAsync(
            contentType == null ? 404 : 200,
            contentType == null ? "Not Found" : "OK",
            contentType ?? string.Empty,
            content
        );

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

string ExtractContent(string requestLine, string userAgentHeader, out string contentType)
{
    if (requestLine.StartsWith("GET /echo/"))
    {
        contentType = "text/plain";
        return GetBodyFromRequestString(requestLine, "GET /echo/").Split(" ")[0];
    }

    if (requestLine.StartsWith("GET /user-agent"))
    {
        contentType = "text/plain";
        return GetBodyFromRequestString(userAgentHeader, "User-Agent: ");
    }

    if (requestLine.StartsWith("GET /files/"))
    {
        contentType = "application/octet-stream";
        return GetBodyFromRequestString(requestLine, "GET /files/").Split(" ")[0];
    }

    if (requestLine.StartsWith("GET / ") || requestLine.StartsWith("GET /HTTP"))
    {
        contentType = "text/plain";
        return string.Empty;
    }

    contentType = null;
    return string.Empty;
}

string GetBodyFromRequestString(string input, string stringToRemove)
{
    return input.StartsWith(stringToRemove, StringComparison.InvariantCultureIgnoreCase) ? input[stringToRemove.Length..] : input;
}


async Task<byte[]> BuildHttpResponseAsync(int statusCode, string status, string contentType, string content)
{
    string baseResponse = $"HTTP/1.1 {statusCode} {status}\r\n";
    if (contentType == "text/plain")
    {
        var response = statusCode == 200 ?
        $"{baseResponse}Content-Type: {contentType}\r\n" +
        $"Content-Length: {content.Length}\r\n\r\n" +
        $"{content}" :
        $"{baseResponse}\r\n";

        return Encoding.UTF8.GetBytes(response);
    }
    else if (contentType == "application/octet-stream")
    {
        var filePath = $"/tmp/data/codecrafters.io/http-server-tester/{content}";

        if (File.Exists($"{filePath}"))
        {
            var fileContent = await File.ReadAllTextAsync($"{filePath}");
            var response = $"{baseResponse}" +
            $"Content-Type: {contentType}\r\n" +
            $"Content-Length: {fileContent.Length}\r\n\r\n" +
            $"{fileContent}";
            return Encoding.UTF8.GetBytes(response);
        }
        else
        {
            return Encoding.UTF8.GetBytes($"HTTP/1.1 {404} {"Not Found"}\r\n\r\n");
        }
    }
    return Encoding.UTF8.GetBytes($"{baseResponse}\r\n");
}
