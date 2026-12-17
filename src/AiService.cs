using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;

namespace Moment {
public static class AiService {
 static AiService() {
  try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch {}
 }

 public static string NormalizeBaseUrl(string url) {
  string trimmed = (url ?? "").Trim().TrimEnd('/');
  return trimmed;
 }

 public static Task<string> TestConnectionAsync(string baseUrl, string apiKey, bool isEn) {
  return Task.Run(() => {
   string clean = NormalizeBaseUrl(baseUrl);
   if (string.IsNullOrEmpty(clean))
    return isEn ? "Please enter a valid endpoint URL." : "请先填写有效的接口地址。";
   string target = clean.EndsWith("/models", StringComparison.OrdinalIgnoreCase) ? clean : clean + "/models";
   try {
    var req = (HttpWebRequest)WebRequest.Create(target);
    req.Method = "GET";
    req.Timeout = 6000;
    req.ReadWriteTimeout = 6000;
    req.Accept = "application/json";
    if (!string.IsNullOrWhiteSpace(apiKey))
     req.Headers["Authorization"] = "Bearer " + apiKey.Trim();
    using (var resp = (HttpWebResponse)req.GetResponse()) {
     int code = (int)resp.StatusCode;
     if (code >= 200 && code < 300)
      return isEn ? ("Connected (HTTP " + code + ")") : ("连接成功（HTTP " + code + "）");
     return isEn ? ("Unexpected status: HTTP " + code) : ("返回异常状态：HTTP " + code);
    }
   } catch (WebException ex) {
    var httpResp = ex.Response as HttpWebResponse;
    if (httpResp != null) {
     int code = (int)httpResp.StatusCode;
     if (code == 401 || code == 403)
      return isEn ? ("Authentication failed (HTTP " + code + ")") : ("鉴权失败，请检查 API Key（HTTP " + code + "）");
     return isEn ? ("Server responded HTTP " + code) : ("接口返回错误：HTTP " + code);
    }
    return (isEn ? "Connection failed: " : "连接失败：") + ex.Message;
   } catch (Exception ex) {
    return (isEn ? "Invalid URL or error: " : "地址无效或请求出错：") + ex.Message;
   }
  });
 }
}
}
