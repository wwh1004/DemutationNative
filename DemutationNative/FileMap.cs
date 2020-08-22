using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DemutationNative {
	internal static unsafe class FileMap {
		const uint GENERIC_READ = 0x80000000;
		const uint FILE_SHARE_READ = 0x00000001;
		const uint OPEN_EXISTING = 3;
		const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;
		const uint PAGE_READONLY = 0x02;
		const uint SEC_IMAGE = 0x1000000;
		const uint SECTION_MAP_READ = 0x0004;
		const uint FILE_MAP_READ = SECTION_MAP_READ;

		[DllImport("kernel32", SetLastError = true, CharSet = CharSet.Auto)]
		static extern SafeFileHandle CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

		[DllImport("kernel32", CharSet = CharSet.Auto, SetLastError = true)]
		static extern SafeFileHandle CreateFileMapping(SafeFileHandle hFile, IntPtr lpAttributes, uint flProtect, uint dwMaximumSizeHigh, uint dwMaximumSizeLow, string lpName);

		[DllImport("kernel32", CharSet = CharSet.Auto, SetLastError = true)]
		static extern IntPtr MapViewOfFile(SafeFileHandle hFileMappingObject, uint dwDesiredAccess, uint dwFileOffsetHigh, uint dwFileOffsetLow, UIntPtr dwNumberOfBytesToMap);

		[DllImport("kernel32", CharSet = CharSet.Auto, SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		static extern bool UnmapViewOfFile(IntPtr lpBaseAddress);

		[DllImport("kernel32", CharSet = CharSet.Auto, SetLastError = true)]
		static extern uint GetFileSize(SafeFileHandle hFile, out uint lpFileSizeHigh);
		const uint INVALID_FILE_SIZE = 0xFFFFFFFF;
		const int NO_ERROR = 0;

		public static void Mmap(string filename, bool mapAsImage, out IntPtr data, out uint length) {
			using (var fileHandle = CreateFile(filename, GENERIC_READ, FILE_SHARE_READ, IntPtr.Zero, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, IntPtr.Zero)) {
				if (fileHandle.IsInvalid)
					throw new IOException($"Could not open file {filename} for reading. Error: {Marshal.GetLastWin32Error():X8}");

				uint sizeLo = GetFileSize(fileHandle, out uint sizeHi);
				int hr;
				if (sizeLo == INVALID_FILE_SIZE && (hr = Marshal.GetLastWin32Error()) != NO_ERROR)
					throw new IOException($"Could not get file size. File: {filename}, error: {hr:X8}");
				var fileSize = ((long)sizeHi << 32) | sizeLo;

				using (var fileMapping = CreateFileMapping(fileHandle, IntPtr.Zero, PAGE_READONLY | (mapAsImage ? SEC_IMAGE : 0), 0, 0, null)) {
					if (fileMapping.IsInvalid)
						throw new InvalidOperationException($"Could not create a file mapping object. File: {filename}, error: {Marshal.GetLastWin32Error():X8}");
					data = MapViewOfFile(fileMapping, FILE_MAP_READ, 0, 0, UIntPtr.Zero);
					if (data == IntPtr.Zero)
						throw new InvalidOperationException($"Could not map file {filename}. Error: {Marshal.GetLastWin32Error():X8}");
					length = (uint)fileSize;
				}
			}
		}

		public static void Dispose(IntPtr addr) {
			if (addr != IntPtr.Zero)
				UnmapViewOfFile(addr);
		}
	}
}
