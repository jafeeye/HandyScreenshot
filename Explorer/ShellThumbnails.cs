using System;
using System.Runtime.InteropServices;

namespace Explorer
{
    internal static class ShellThumbnails
    {
        [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IServiceProvider
        {
            [PreserveSig]int QueryService(ref Guid service,ref Guid iid,out IntPtr result);
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryActiveView(IntPtr browser,out IntPtr view);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetViewSize(IntPtr view,uint mode,int pixels);

        internal static bool SetSize(object browser,int pixels)
        {
            IntPtr shell=IntPtr.Zero,view=IntPtr.Zero,folderView=IntPtr.Zero;
            try
            {
                var service=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
                var browserId=new Guid("000214E2-0000-0000-C000-000000000046");
                if(((IServiceProvider)browser).QueryService(ref service,ref browserId,out shell)<0)return false;
                // ABI slots from the Windows SDK's IShellBrowser and IFolderView2 definitions.
                var query=Marshal.GetDelegateForFunctionPointer<QueryActiveView>(
                    Marshal.ReadIntPtr(Marshal.ReadIntPtr(shell),15*IntPtr.Size));
                if(query(shell,out view)<0)return false;
                var folderViewId=new Guid("1AF3A467-214F-4298-908E-06B03E0B39F9");
                if(Marshal.QueryInterface(view,ref folderViewId,out folderView)<0)return false;
                var setSize=Marshal.GetDelegateForFunctionPointer<SetViewSize>(
                    Marshal.ReadIntPtr(Marshal.ReadIntPtr(folderView),35*IntPtr.Size));
                return setSize(folderView,5,pixels)>=0;
            }
            catch(InvalidCastException){return false;}
            catch(COMException){return false;}
            finally
            {
                if(folderView!=IntPtr.Zero)Marshal.Release(folderView);
                if(view!=IntPtr.Zero)Marshal.Release(view);
                if(shell!=IntPtr.Zero)Marshal.Release(shell);
            }
        }
    }
}
