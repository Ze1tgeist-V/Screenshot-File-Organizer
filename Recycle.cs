using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;

namespace Organizer {
    // Use only the native recycle method. There is no permanent-delete fallback.
    static class Recycle {
        [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IItem {
            void BindToHandler(IntPtr ctx,ref Guid handler,ref Guid iid,out ITransfer source);
            void GetParent(out IItem parent);
        }
        [ComImport,Guid("00adb003-bde9-45c6-8e29-d09f9353e108"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITransfer {
            void Advise(IntPtr sink,out uint cookie);
            void Unadvise(uint cookie);
            void SetProperties(IntPtr x);
            void OpenItem(IntPtr item,uint flags,ref Guid iid,out IntPtr result);
            void MoveItem(IntPtr item,IntPtr parent,IntPtr name,uint flags,out IntPtr result);
            void RecycleItem(IItem item,IItem bin,uint flags,out IItem result);
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
        static extern void SHCreateItemFromParsingName(string name,IntPtr ctx,ref Guid iid,out IItem item);
        static void Release(object o){if(o!=null)Marshal.ReleaseComObject(o);}
        internal static void Check(string path,bool folder){
            if(!Path.IsPathRooted(path) || path.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)
                throw new IOException("Only local fixed drives are supported.");
            var attrs=File.GetAttributes(path);
            if(((attrs&FileAttributes.Directory)!=0)!=folder)throw new IOException("Item type changed.");
            if(folder){
                if((attrs&(FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))!=0 ||
                    System.Linq.Enumerable.Any(Directory.EnumerateFileSystemEntries(path)))
                    throw new IOException("Folder is protected or no longer empty.");
            }else Batch.GuardFile(path);
        }
        internal sealed class UnconfirmedException : IOException {
            internal UnconfirmedException():base("Unconfirmed. Check the original location and Recycle Bin."){}
        }
        internal static void Send(string path,bool folder,Action check){
            Check(path,folder);
            Guid iid=typeof(IItem).GUID, transfer=typeof(ITransfer).GUID;
            Guid handler=new Guid("D5E346A1-F753-4932-B403-4574800E2498");
            IItem item=null,parent=null,bin=null,result=null;
            ITransfer source=null;
            try{
                SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out item);
                item.GetParent(out parent);
                SHCreateItemFromParsingName("::{645FF040-5081-101B-9F08-00AA002F954E}",IntPtr.Zero,ref iid,out bin);
                parent.BindToHandler(IntPtr.Zero,ref handler,ref transfer,out source);
                Check(path,folder);
                check();
                try{source.RecycleItem(item,bin,0x80,out result);}
                catch(COMException e){
                    if(!File.Exists(path)&&!Directory.Exists(path))throw new UnconfirmedException();
                    if(e.ErrorCode==unchecked((int)0x80270021)||e.ErrorCode==unchecked((int)0x80070005))
                        throw new IOException("Windows denied access. File unchanged.");
                    throw new IOException("Windows could not recycle this item ("+e.ErrorCode.ToString("X8")+").");
                }
                if(result==null||File.Exists(path)||Directory.Exists(path))
                    throw new UnconfirmedException();
            }finally{
                Release(result);Release(source);Release(bin);Release(parent);Release(item);
            }
        }
        internal static System.Threading.Tasks.Task InApartment(Action action){
            var result=new System.Threading.Tasks.TaskCompletionSource<bool>();
            var thread=new Thread(()=>{try{action();result.SetResult(true);}catch(Exception ex){result.SetException(ex);}}){IsBackground=true};
            thread.SetApartmentState(ApartmentState.STA);thread.Start();return result.Task;
        }
    }
}
