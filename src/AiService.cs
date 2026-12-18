using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Moment {
 internal sealed class AiJob {
  readonly object gate=new object();
  Process active;
  HttpWebRequest activeReq;
  bool stopped;
  internal void Cancel(){
   lock(gate){
    stopped=true;
    if(activeReq!=null)try{activeReq.Abort();}catch{}
    if(active!=null)try{active.Kill();}catch(InvalidOperationException){}
   }
  }
  internal byte[] Run(object config,byte[] image=null){
   if(image==null){
    lock(gate){if(stopped)throw new OperationCanceledException();}
    try{
     return BackendService.PostJson("/ai/run",config,180000,req=>{
      lock(gate){
       if(stopped){req.Abort();throw new OperationCanceledException();}
       activeReq=req;
      }
     });
    }catch(OperationCanceledException){throw;}
    catch(IOException ex){
     if(ex.Message!=null&&ex.Message.StartsWith("HTTP "))throw;
     lock(gate){activeReq=null;if(stopped)throw new OperationCanceledException();}
    }catch{
     lock(gate){activeReq=null;if(stopped)throw new OperationCanceledException();}
    }finally{lock(gate){activeReq=null;}}
   }
   using(var process=new Process{StartInfo=LocalPhoto.Worker("ai")})
   using(var buffer=new MemoryStream()){
    lock(gate){
     if(stopped)throw new OperationCanceledException();
     process.Start();active=process;
    }
    try{
     var line=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(config)+"\n");
     using(var input=process.StandardInput.BaseStream){
      input.Write(line,0,line.Length);
      if(image!=null)input.Write(image,0,image.Length);
     }
     process.StandardOutput.BaseStream.CopyTo(buffer);process.WaitForExit();
     if(process.ExitCode!=0)throw new IOException(process.ExitCode>=300&&process.ExitCode<=599?"HTTP "+process.ExitCode:"AI 请求失败，请检查接口、网络与模型输出。");
     return buffer.ToArray();
    }finally{lock(gate){active=null;}}
   }
  }
 }
 public static class AiService {
  public static string NormalizeBaseUrl(string url){return (url??"").Trim().TrimEnd('/');}
  public static Task<string> TestConnectionAsync(string baseUrl,string apiKey,bool isEn){
   return Task.Run(()=>{
    var url=NormalizeBaseUrl(baseUrl);
    if(!url.EndsWith("/models",StringComparison.OrdinalIgnoreCase))url+="/models";
    try{
     var code=Encoding.ASCII.GetString(new AiJob().Run(new{task="test",url,key=apiKey}));
     return (isEn?"Connected":"连接成功")+" (HTTP "+code+")";
    }catch(Exception ex){return (isEn?"Connection failed: ":"连接失败：")+ex.Message;}
   });
  }
 }
}
