using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace PdfToolbox
{
    static class WordExport
    {
        internal static bool Installed {get{return Type.GetTypeFromProgID("Word.Application")!=null;}}
        internal static Source Inspect(string path)
        {
            var file=new FileInfo(path);
            string ext=file.Extension.ToLowerInvariant();
            if((ext!=".docx" && ext!=".doc") || file.Name.StartsWith("~$"))
                throw new ArgumentException("请选择 .doc 或 .docx 格式的 Word 文档。");
            if(!file.Exists || file.Length==0)throw new IOException("文件不存在或内容为空。");
            return new Source{Path=file.FullName,Bytes=file.Length,Stamp=file.LastWriteTimeUtc.Ticks};
        }

        // Run just this export on an STA, never attach to a running Word session.
        public static void Write(string path,string output,CancellationToken token)
        {
            Inspect(path);
            if(!Installed)throw new InvalidOperationException("Word 转 PDF 需要安装并激活桌面版 Microsoft Word。");
            Exception error=null;
            var worker=new Thread(()=>{
                try {ConvertDocument(path,output,token);}
                catch(Exception ex){error=ex;}
            });
            worker.IsBackground=true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            worker.Join();
            token.ThrowIfCancellationRequested();
            if(error!=null)throw new IOException("Word 无法导出。请检查 Word 是否已激活，文档是否加密、处于受保护视图或已损坏。\n"+error.Message,error);
        }

        static void ConvertDocument(string path,string output,CancellationToken token)
        {
            dynamic app=null,documents=null,doc=null;
            bool owned=false;
            try
            {
                token.ThrowIfCancellationRequested();
                app=Activator.CreateInstance(Type.GetTypeFromProgID("Word.Application",true));
                documents=app.Documents;
                if(app.Visible || documents.Count!=0)throw new IOException("无法启动独立的 Word 实例。");
                owned=true;
                app.AutomationSecurity=3; // msoAutomationSecurityForceDisable
                app.DisplayAlerts=0;
                token.ThrowIfCancellationRequested();
                doc=documents.OpenNoRepairDialog(FileName:path,ConfirmConversions:false,ReadOnly:true,
                    AddToRecentFiles:false,Visible:false,PasswordDocument:Guid.NewGuid().ToString("N"),
                    NoEncodingDialog:true);
                if(doc==null)throw new IOException("Word 未能以只读模式打开此文档。");
                token.ThrowIfCancellationRequested();
                // wdExportFormatPDF, print quality, final content without tracked-change markup.
                doc.ExportAsFixedFormat(OutputFileName:output,ExportFormat:17,OpenAfterExport:false,
                    OptimizeFor:0,Item:0,IncludeDocProps:false,CreateBookmarks:1);
            }
            finally
            {
                if(doc!=null)
                {
                    try {doc.Close(0);}catch(COMException){}
                    Marshal.FinalReleaseComObject((object)doc);
                }
                if(documents!=null)Marshal.FinalReleaseComObject((object)documents);
                if(app!=null)
                {
                    if(owned)try {app.Quit(0);}catch(COMException){}
                    Marshal.FinalReleaseComObject((object)app);
                }
            }
        }
    }
}
