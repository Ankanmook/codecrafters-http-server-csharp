using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

// You can use print statements as follows for debugging, they'll be visible when running tests.
Console.WriteLine("Logs from your program will appear here!");

TcpListener server = new(IPAddress.Any, 4221);
server.Start();
var socket = server.AcceptSocket(); // wait for client
Console.WriteLine("Client connected.");

var buffer = new byte[1024];
var byteRead = socket.Receive(buffer); // receive request
var request = Encoding.UTF8.GetString(buffer, 0, byteRead);
Console.WriteLine("Request received.");

var lines = request.Split("\r\n");
string userAgentContent = string.Empty;
foreach(var l in lines){
    if(l.StartsWith("User-Agent: ")){
        userAgentContent = l.Substring("User-Agent: ".Length);
        break;
    }
}

var line = lines.First();

var response = line.Contains("GET /user-agent HTTP/1.1") ?
    Encoding.UTF8.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {userAgentContent.Length}\r\n\r\n{userAgentContent}") :
    Encoding.UTF8.GetBytes("HTTP/1.1 404 Not Found\r\n\r\n");

socket.Send(response); // send response
Console.WriteLine("Response sent.");
socket.Close();

