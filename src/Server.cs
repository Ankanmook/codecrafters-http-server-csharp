using System.IO.Compression;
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

    // Run each connection concurrently
    _ = ProcessRequestAsyc(socket);
}

async Task ProcessRequestAsyc(Socket socket)
{
    try
    {
        bool keepAlive = true;

        while (keepAlive)
        {
            var request = await ReadRequestAsync(socket);
            Console.WriteLine("Request received.");

            var (requestLine, userAgentHeader, body, encoding, connectionHeader) = ParseRequest(request);
            var content = ExtractContent(requestLine, userAgentHeader, out bool isPost, out string contentType);

            keepAlive = !connectionHeader.Trim().Equals("close", StringComparison.OrdinalIgnoreCase);

            var response = isPost ?
            await BuildHttpPostResponseAsync(201, "Created", contentType, content, body, encoding, keepAlive) :
            await BuildHttpGetResponseAsync(
                contentType == null ? 404 : 200,
                contentType == null ? "Not Found" : "OK",
                contentType ?? string.Empty,
                content,
                encoding,
                keepAlive
            );

            await socket.SendAsync(response, SocketFlags.None); // send response
            Console.WriteLine("Response sent.");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error: {ex.Message}");
    }
    finally
    {
        if (socket.Connected)
        {
            socket.Shutdown(SocketShutdown.Both);
            socket.Close();
            Console.WriteLine("Client disconnected.");
        }
    }
}

async Task<string> ReadRequestAsync(Socket socket)
{
    var buffer = new byte[4096];

    var requestBuilder = new StringBuilder();

    while (true)
    {
        var bytesRead = await socket.ReceiveAsync(buffer);
        if (bytesRead == 0) break; // client closed connection

        requestBuilder.Append(Encoding.UTF8.GetString(buffer, 0, bytesRead));

        // Headers are terminated by a blank line
        if (requestBuilder.ToString().Contains("\r\n\r\n")) break;
    }

    return requestBuilder.ToString();
}

(string requestLine, string userAgentHeader, string body, string encoding, string connectionHeader) ParseRequest(string request)
{
    var lines = request.Split("\r\n");
    var requestLine = lines.FirstOrDefault() ?? string.Empty;
    var userAgent = lines.FirstOrDefault(l => l.StartsWith("User-Agent:")) ?? string.Empty;
    var encoding = GetBodyFromRequestString(lines.FirstOrDefault(l => l.StartsWith("Accept-Encoding:", StringComparison.OrdinalIgnoreCase)) ??
     string.Empty, "Accept-Encoding: ");

    var connectionHeader = GetBodyFromRequestString(lines.FirstOrDefault(l => l.StartsWith("Connection:", StringComparison.OrdinalIgnoreCase)) ??
    string.Empty, "Connection: ");

    var body = request.Contains("\r\n\r\n")
        ? request.Split("\r\n\r\n").LastOrDefault() ?? string.Empty
        : string.Empty;

    return (requestLine, userAgent, body, encoding, connectionHeader);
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

async Task<byte[]> BuildHttpPostResponseAsync(int statusCode, string status, string contentType, string fileName, string body, string encoding, bool keepAlive)
{
    string baseResponse = $"HTTP/1.1 {statusCode} {status}\r\n";

    var saveFilePath = $"{fileBasePath}{fileName}";
    await File.WriteAllTextAsync(saveFilePath, body);
    return Encoding.UTF8.GetBytes($"{baseResponse}\r\n");
}

async Task<byte[]> BuildHttpGetResponseAsync(int statusCode, string status, string contentType, string content, string encoding, bool keepAlive)
{
    var baseResponse = $"HTTP/1.1 {statusCode} {status}\r\n";

    var useGzip = encoding?.ToLowerInvariant().Contains("gzip", StringComparison.InvariantCultureIgnoreCase) == true;

    if (contentType == "text/plain")
    {
        var bodyBytes = useGzip ? CompressContent(content) : Encoding.UTF8.GetBytes(content);

        var header = $"{baseResponse}" +
        $"Content-Type: {contentType}\r\n" +
        $"{GetContentEncoding(encoding)}" +
        $"{GetConnectionHeader(keepAlive)}" +
        $"Content-Length: {bodyBytes.Length}\r\n\r\n";

        var headerBytes = Encoding.UTF8.GetBytes(header);
        return Combine(headerBytes, bodyBytes);
    }
    else if (contentType == "application/octet-stream")
    {
        var filePath = $"{fileBasePath}{content}";

        if (File.Exists($"{filePath}"))
        {
            var fileContent = await File.ReadAllTextAsync($"{filePath}");
            var bodyBytes = useGzip ? CompressContent(fileContent) : Encoding.UTF8.GetBytes(fileContent);

            var header = $"{baseResponse}" +
            $"Content-Type: {contentType}\r\n" +
            $"{GetContentEncoding(encoding)}" +
            $"{GetConnectionHeader(keepAlive)}" +
            $"Content-Length: {bodyBytes.Length}\r\n\r\n";

            var headerBytes = Encoding.UTF8.GetBytes(header);

            return Combine(headerBytes, bodyBytes);
        }
        else
        {
            return Encoding.UTF8.GetBytes($"HTTP/1.1 {404} {"Not Found"}\r\n\r\n");
        }
    }
    return Encoding.UTF8.GetBytes($"{baseResponse}\r\n");
}

byte[] CompressContent(string content)
{
    var bytes = Encoding.UTF8.GetBytes(content);

    using var output = new MemoryStream();
    using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
    {
        gzip.Write(bytes, 0, bytes.Length);
    }
    return output.ToArray();
}

byte[] Combine(byte[] first, byte[] second)
{
    var result = new byte[first.Length + second.Length];
    Buffer.BlockCopy(first, 0, result, 0, first.Length);
    Buffer.BlockCopy(second, 0, result, first.Length, second.Length);
    return result;
}

string GetContentEncoding(string? encoding)
{
    return !string.IsNullOrEmpty(encoding) &&
        encoding.Split(',')
        .Any(scheme => scheme.Trim().Equals("gzip", StringComparison.OrdinalIgnoreCase)) ?
        $"Content-Encoding: gzip\r\n" :
        string.Empty;
}

string GetConnectionHeader(bool keepAlive)
{
    return keepAlive ?
    string.Empty :
    "Connection: close\r\n";
}