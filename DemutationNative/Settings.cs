namespace DemutationNative {
	internal static class Settings {
		private static string _filePath;
		private static int _bitness;
		private static ulong _imageBase;
		private static bool _isForcingImageBase;
		private static uint _functionRVA;
		private static uint _jmpRVA;
		private static uint _jmpFOA;
		private static uint _newCodeRVA;
		private static uint _newCodeFOA;
		private static bool _isVerbose;

		public static string FilePath {
			get => _filePath;
			set => _filePath = value;
		}

		public static int Bitness {
			get => _bitness;
			set => _bitness = value;
		}

		public static ulong ImageBase {
			get => _imageBase;
			set => _imageBase = value;
		}

		public static bool IsForcingImageBase {
			get => _isForcingImageBase;
			set => _isForcingImageBase = value;
		}

		public static uint FunctionRVA {
			get => _functionRVA;
			set => _functionRVA = value;
		}

		public static uint JmpRVA {
			get => _jmpRVA;
			set => _jmpRVA = value;
		}

		public static uint JmpFOA {
			get => _jmpFOA;
			set => _jmpFOA = value;
		}

		public static uint NewCodeRVA {
			get => _newCodeRVA;
			set => _newCodeRVA = value;
		}

		public static uint NewCodeFOA {
			get => _newCodeFOA;
			set => _newCodeFOA = value;
		}

		public static bool IsVerbose {
			get => _isVerbose;
			set => _isVerbose = value;
		}
	}
}
