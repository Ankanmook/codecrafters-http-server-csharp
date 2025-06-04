using System.IO.Enumeration;
using System.Net;
using System.Net.Sockets;
using System.Text;

const string fileBasePath = "/tmp/data/codecrafters.io/http-server-tester/";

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
        var request = await ReadRequestAsync(socket);
        Console.WriteLine("Request received.");

        var (requestLine, userAgentHeader, body, encoding) = ParseRequest(request);
        var content = ExtractContent(requestLine, userAgentHeader, out bool isPost, out string contentType);

        var response = isPost ?
        await BuildHttpPostResponseAsync(201, "Created", contentType, content, body, encoding) :
        await BuildHttpGetResponseAsync(
            contentType == null ? 404 : 200,
            contentType == null ? "Not Found" : "OK",
            contentType ?? string.Empty,
            content,
            encoding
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

async Task<string> ReadRequestAsync(Socket socket)
{
    var buffer = new byte[4096];
    var bytesRead = await socket.ReceiveAsync(buffer);
    return Encoding.UTF8.GetString(buffer, 0, bytesRead);
}

(string requestLine, string userAgentHeader, string body, string encoding) ParseRequest(string request)
{
    var lines = request.Split("\r\n");
    var requestLine = lines.FirstOrDefault() ?? string.Empty;
    var userAgent = lines.FirstOrDefault(l => l.StartsWith("User-Agent:")) ?? string.Empty;
    var encoding = GetBodyFromRequestString(lines.FirstOrDefault(l => l.StartsWith("Accept-Encoding:")) ??
     string.Empty, "Accept-Encoding: ");

    var body = request.Contains("\r\n\r\n")
        ? request.Split("\r\n\r\n").LastOrDefault() ?? string.Empty
        : string.Empty;

    return (requestLine, userAgent, body, encoding);
}


string ExtractContent(string requestLine, string userAgentHeader, out bool isPost, out string contentType)
{
    isPost = false;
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

    if (requestLine.StartsWith("POST /files/"))
    {
        isPost = true;
        contentType = "application/octet-stream";
        return GetBodyFromRequestString(requestLine, "POST /files/").Split(" ")[0];
    }

    contentType = null;
    return string.Empty;
}

string GetBodyFromRequestString(string input, string stringToRemove)
{
    return input.StartsWith(stringToRemove, StringComparison.InvariantCultureIgnoreCase) ?
    input[stringToRemove.Length..] :
    input;
}

async Task<byte[]> BuildHttpPostResponseAsync(int statusCode, string status, string contentType, string fileName, string body, string encoding)
{
    string baseResponse = $"HTTP/1.1 {statusCode} {status}\r\n";

    var saveFilePath = $"{fileBasePath}{fileName}";
    await File.WriteAllTextAsync(saveFilePath, body);
    return Encoding.UTF8.GetBytes($"{baseResponse}\r\n");
}

async Task<byte[]> BuildHttpGetResponseAsync(int statusCode, string status, string contentType, string content, string encoding)
{
    string baseResponse = $"HTTP/1.1 {statusCode} {status}\r\n";
    if (contentType == "text/plain")
    {
        var response = statusCode == 200 ?
        $"{baseResponse}" +
        $"Content-Type: {contentType}\r\n" +
        $"{GetContentEncoding(encoding)}" +
        $"Content-Length: {content.Length}\r\n\r\n" +
        $"{content}" :
        $"{baseResponse}\r\n";

        return Encoding.UTF8.GetBytes(response);
    }
    else if (contentType == "application/octet-stream")
    {
        var filePath = $"{fileBasePath}{content}";

        if (File.Exists($"{filePath}"))
        {
            var fileContent = await File.ReadAllTextAsync($"{filePath}");
            var response = $"{baseResponse}" +
            $"Content-Type: {contentType}\r\n" +
            $"{GetContentEncoding(encoding)}" +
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

string GetContentEncoding(string encoding)
{
    return encoding
        .Split(',')
        .Any(scheme => scheme.Trim().Equals("gzip", StringComparison.OrdinalIgnoreCase)) ?
        $"Content-Encoding: {encoding}\r\n" :
        string.Empty;
}