using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Moment {
 internal static class BackendService {
  static readonly object Gate=new object();
  static Process serverProc;
  static int serverPort;
  static string serverToken;
  static bool exitHooked;

  static void StopLocked(){
   if(serverProc!=null){
    try{
     if(!serverProc.HasExited&&serverPort>0&&!string.IsNullOrEmpty(serverToken)){
      var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+serverPort+"/shutdown");
      req.Method="POST";req.Timeout=1200;req.ContentLength=0;
      req.Headers["X-Moment-Token"]=serverToken;
      using(req.GetResponse()){}
     }
    }catch{}
    try{if(!serverProc.HasExited&&!serverProc.WaitForExit(800))serverProc.Kill();}catch{}
    try{serverProc.Dispose();}catch{}
    serverProc=null;serverPort=0;serverToken=null;
   }
  }

  internal static void Shutdown(){
   lock(Gate)StopLocked();
  }

  static void EnsureStarted(out int port,out string token){
   lock(Gate){
    if(!exitHooked){exitHooked=true;AppDomain.CurrentDomain.ProcessExit+=(s,e)=>Shutdown();}
    if(serverProc!=null&&!serverProc.HasExited&&serverPort>0&&!string.IsNullOrEmpty(serverToken)){
     port=serverPort;token=serverToken;return;
    }
    StopLocked();
    var info=LocalPhoto.Worker("server");
    info.RedirectStandardInput=false;
    info.RedirectStandardOutput=true;
    var p=Process.Start(info);
    string line=p.StandardOutput.ReadLine();
    if(string.IsNullOrWhiteSpace(line)){
     try{if(!p.HasExited)p.Kill();}catch{}
     p.Dispose();
     throw new IOException("Local backend failed to start.");
    }
    var dict=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(line);
    serverProc=p;
    serverPort=Convert.ToInt32(dict["port"]);
    serverToken=Convert.ToString(dict["token"]);
    port=serverPort;token=serverToken;
   }
  }

  internal static byte[] Request(string method,string path,byte[] body=null,string contentType="application/json; charset=utf-8",int timeoutMs=120000,Action<HttpWebRequest> onRequest=null){
   int port;string token;
   EnsureStarted(out port,out token);
   var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+port+path);
   req.Method=method;
   req.Timeout=timeoutMs;
   req.ReadWriteTimeout=timeoutMs;
   req.Proxy=null;
   req.Headers["X-Moment-Token"]=token;
   if(onRequest!=null)onRequest(req);
   if(body!=null){
    req.ContentType=contentType;
    req.ContentLength=body.Length;
    using(var s=req.GetRequestStream())s.Write(body,0,body.Length);
   }else if(method=="POST"){
    req.ContentLength=0;
   }
   try{
    using(var resp=(HttpWebResponse)req.GetResponse())
    using(var ms=new MemoryStream()){
     resp.GetResponseStream().CopyTo(ms);
     return ms.ToArray();
    }
   }catch(WebException ex){
    var httpResp=ex.Response as HttpWebResponse;
    if(httpResp!=null){
     int code=(int)httpResp.StatusCode;
     httpResp.Close();
     if(code>=300&&code<=599)throw new IOException("HTTP "+code);
    }
    lock(Gate)StopLocked();
    throw;
   }
  }

  internal static byte[] PostJson(string path,object payload,int timeoutMs=120000,Action<HttpWebRequest> onRequest=null){
   var json=new JavaScriptSerializer{MaxJsonLength=32000000}.Serialize(payload);
   return Request("POST",path,Encoding.UTF8.GetBytes(json),"application/json; charset=utf-8",timeoutMs,onRequest);
  }

  internal static string GetJson(string path,int timeoutMs=15000){
   return Encoding.UTF8.GetString(Request("GET",path,null,null,timeoutMs));
  }

  internal static Dictionary<string,object> LibrarySummary(string root){
   var raw=Encoding.UTF8.GetString(PostJson("/library/summary",new{root},15000));
   return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(raw);
  }

  internal static Dictionary<string,object> ClassifyDocuments(object items){
   var raw=Encoding.UTF8.GetString(PostJson("/library/docs/classify",new{items},15000));
   return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(raw);
  }
 }
}
