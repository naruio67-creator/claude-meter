using System;using System.IO;class F{static int Main(string[] a){string dir=AppDomain.CurrentDomain.BaseDirectory;if(a[0]=="agents"){Console.Write(File.Exists(dir+"chats.json")?File.ReadAllText(dir+"chats.json"):"[]");return 0;}
File.AppendAllText(dir+"log.txt",string.Join(" ",a)+"\n");
string m=File.ReadAllText(dir+"mode.txt").Trim();
if(a[0]=="auth"){Console.WriteLine("{\n  \"loggedIn\": "+(m=="out"?"false":"true")+"\n}");return m=="out"?1:0;}
string rep=m=="out"?"":",\"usage_report\":{\"session\":{},\"rate_limits\":{\"limits\":[{\"kind\":\"session\",\"percent\":"+(File.Exists(dir+"session.txt")?File.ReadAllText(dir+"session.txt").Trim():"34")+",\"resets_at\":\""+DateTime.UtcNow.AddHours(2.1).ToString("o")+"\",\"severity\":\"normal\"},{\"kind\":\"weekly_all\",\"percent\":"+m+",\"resets_at\":\""+DateTime.UtcNow.AddDays(3.2).ToString("o")+"\",\"severity\":\"normal\"}]}}";
Console.WriteLine("{\"type\":\"system\"}");Console.WriteLine("{\"type\":\"assistant\""+rep+"}");Console.WriteLine("{\"type\":\"result\",\"is_error\":false}");return 0;}}
