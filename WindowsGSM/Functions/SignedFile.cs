using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace WindowsGSM.Functions
{
    // Is a downloaded program really from who it should be?
    public static class SignedFile
    {
        // publisher: the name in the certificate, e.g. "Oracle America, Inc."
        // Throws if Windows doesn't trust the signature or it's from somebody else.
        public static void Check(string path, string publisher)
        {
            int result = Verify(path);
            if (result != 0) { throw new InvalidDataException($"{Path.GetFileName(path)} has no valid signature (0x{result:X8}), so it isn't started."); }

#pragma warning disable SYSLIB0057 // The new loader can't read the certificate out of a program
            using (var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(path)))
#pragma warning restore SYSLIB0057
            {
                string name = certificate.GetNameInfo(X509NameType.SimpleName, false);
                if (name != publisher) { throw new InvalidDataException($"{Path.GetFileName(path)} is signed by {name} and not by {publisher}, so it isn't started."); }
            }
        }

        private static int Verify(string path)
        {
            var file = new FileInfo { Size = Marshal.SizeOf<FileInfo>(), Path = path };
            IntPtr fileInfo = Marshal.AllocHGlobal(file.Size);
            try
            {
                Marshal.StructureToPtr(file, fileInfo, false);
                var data = new TrustData { Size = Marshal.SizeOf<TrustData>(), Ui = 2 /* none */, Choice = 1 /* a file */, File = fileInfo, State = 0, Flags = 0 };
                Guid action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // Authenticode
                return WinVerifyTrust(new IntPtr(-1), ref action, ref data);
            }
            finally
            {
                Marshal.DestroyStructure<FileInfo>(fileInfo);
                Marshal.FreeHGlobal(fileInfo);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileInfo
        {
            public int Size;
            [MarshalAs(UnmanagedType.LPWStr)] public string Path;
            public IntPtr Handle, KnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TrustData
        {
            public int Size;
            public IntPtr PolicyCallback, SipClient;
            public int Ui, Revocation, Choice;
            public IntPtr File;
            public int State;
            public IntPtr StateData, Url;
            public int Flags, UiContext;
            public IntPtr Signature;
        }

        [DllImport("wintrust.dll")]
        private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
    }
}
