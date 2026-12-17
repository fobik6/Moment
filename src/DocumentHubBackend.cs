using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Animation;
using System.Windows;
using System.Windows.Media;

namespace Moment {
 public partial class MainWindow {
  static readonly Dictionary<string,string> documentFormats = BuildDocumentFormats();
  static Dictionary<string,string> BuildDocumentFormats() {
   var formats = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   Action<string,string> add = (category, extensions) => {
    foreach (string ext in extensions.Split(' ')) formats.Add("." + ext, category);
   };
   add("office", "doc docx wps rtf odt pages");
   add("pdf", "pdf epub mobi azw3 djvu fb2 chm ofd caj");
   add("data", "xls xlsx et csv tsv ods num numbers");
   add("slide", "ppt pptx dps odp pps key");
   add("code", "txt md markdown log ini cfg conf tex org json xml yaml yml toml html htm css js ts cs py java c cpp h sql sh ps1 bat");
   add("other", "zip rar 7z tar gz xmind mmap vsdx psd ai fig sketch cad dwg");
   return formats;
  }

  static string DocumentCategoryOf(Memory m) {
   string ext = System.IO.Path.GetExtension(m.File);
   if (string.IsNullOrEmpty(ext)) ext = System.IO.Path.GetExtension(m.Name);
   string category;
   return documentFormats.TryGetValue(ext ?? "", out category) ? category : "other";
  }

 }
}
