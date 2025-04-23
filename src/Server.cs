using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

// You can use print statements as follows for debugging, they'll be visible when running tests.
Console.WriteLine("Logs from your program will appear here!");

TcpListener server = new(IPAddress.Any, 4221);
server.Start();
var socket = server.AcceptSocket(); // wait for client
Console.WriteLine("Client connected.");

var buffer =new byte[1024];
var byteRead = socket.Receive(buffer); // receive request

Console.WriteLine("Request received.");

//converting byte to string
var request = Encoding.UTF8.GetString(buffer,0, byteRead);

var lines = request.Split("\r\n\r\n");
var line = lines.First();
var condition = line.Contains("GET / HTTP/1.1");
if(condition){
    var response = Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\n\r\n");
    socket.Send(response); // send response
}
else{
    var response = Encoding.UTF8.GetBytes("HTTP/1.1 404 Not Found\r\n\r\n");
    socket.Send(response); // send response
}

socket.Close();