using System;
using System.Runtime.InteropServices;

namespace Organizer {
    internal static class Picker {
        [ComImport,Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class OpenDialog {}
        [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IItem {
            void BindToHandler(); void GetParent();
            void GetDisplayName(uint option,[MarshalAs(UnmanagedType.LPWStr)]out string result);
        }
        [ComImport,Guid("d57c7288-d4ad-4768-be02-9d969532d960"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IOpen {
            [PreserveSig] int Show(IntPtr hwnd);
            void SetFileTypes();void SetFileTypeIndex();void GetFileTypeIndex();void Advise();void Unadvise();
            void SetOptions(uint options);void GetOptions(out uint options);
            void SetDefaultFolder(IItem item); void SetFolder(IItem item); void GetFolder(); void GetCurrentSelection();
            void SetFileName(); void GetFileName(); void SetTitle([MarshalAs(UnmanagedType.LPWStr)]string title);
            void SetOkButtonLabel(); void SetFileNameLabel(); void GetResult(out IItem path);
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out IItem item);
        public static string Choose(IntPtr owner,string path) {
            var dialog=(IOpen)new OpenDialog();
            IItem initial=null,result=null;
            try {
                uint opts; dialog.GetOptions(out opts);
                dialog.SetOptions(opts | 0x20 | 0x40 | 0x800 | 0x02000000);
                dialog.SetTitle("Choose a folder to organize");
                Guid iid=typeof(IItem).GUID;
                if(System.IO.Directory.Exists(path) && SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out initial)==0)
                    dialog.SetFolder(initial);
                int hr=dialog.Show(owner);
                if(hr==unchecked((int)0x800704C7)) return null;
                Marshal.ThrowExceptionForHR(hr);
                dialog.GetResult(out result);
                string p;result.GetDisplayName(0x80058000,out p);
                return p;
            } finally {
                if(initial!=null) Marshal.ReleaseComObject(initial);
                if(result!=null) Marshal.ReleaseComObject(result);
                Marshal.ReleaseComObject(dialog);
            }
        }
    }
}
