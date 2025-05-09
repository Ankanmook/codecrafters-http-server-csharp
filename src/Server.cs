using System.Net;
using System.Net.Mime;
using System.Net.Sockets;
using System.Text;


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
        var isFiles = line.StartsWith("GET /files/");
        var isRoot = line.StartsWith("GET / ") || line.StartsWith("GET /HTTP");


        //if file does not exist in the directory then 404 not found
        //else fetch the file and open its content and sent the content size and content in utf 8 response

        var content = isEcho ? GetBodyFromRequestString(line, "GET /echo/").Split(" ")[0] :
        isUserAgent && userAgent != null ? GetBodyFromRequestString(userAgent, "User-Agent: ") :
        isFiles ? GetBodyFromRequestString(line, "GET /files/").Split(" ")[0] :
        string.Empty;

        var response = isEcho || isUserAgent ?
            BuildHttpResponse(200, "OK", "text/plain", content) :
            isFiles ?
            BuildHttpResponse(200, "OK", "application/octet-stream", content) :
            isRoot ?
            BuildHttpResponse(200, "OK", "text/plain", content) :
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
    if (contentType == "text/plain")
    {
        return statusCode == 200 ?
        Encoding.UTF8.GetBytes($"HTTP/1.1 {statusCode} {status}\r\nContent-Type: {contentType}\r\nContent-Length: {content.Length}\r\n\r\n{content}") :
        Encoding.UTF8.GetBytes($"HTTP/1.1 {statusCode} {status}\r\n\r\n");
    }
    else if (contentType == "application/octet-stream")
    {
        Console.WriteLine(Directory.GetCurrentDirectory().ToString());
        if (File.Exists($"/tmp/data/codecrafters.io/http-server-tester/{content}"))
        {
            // get file content in content string above
            string fileContent = File.ReadAllText($"/tmp/data/codecrafters.io/http-server-tester/{content}");
            return Encoding.UTF8.GetBytes($"HTTP/1.1 {statusCode} {status}\r\nContent-Type: {contentType}\r\nContent-Length: {fileContent.Length}\r\n\r\n{fileContent}");
        }else{
            return Encoding.UTF8.GetBytes($"HTTP/1.1 {404} {"Not Found"}\r\n\r\n");
        }
    }
    return Encoding.UTF8.GetBytes($"HTTP/1.1 {statusCode} {status}\r\n\r\n");
}
