#nullable disable // Vendored XtermSharp body: pre-nullable upstream code (see CONTRIBUTING.md).
using System;
namespace XtermSharp.Net
{
	/// <summary>
	/// Helper methods for decoding UTF-8 rune boundaries from raw bytes.
	/// </summary>
	internal class RuneExt
	{
		/// <summary>
		/// Gets the expected UTF-8 encoded byte length for a leading byte.
		/// </summary>
		/// <param name="b">The leading byte.</param>
		/// <returns>The expected byte count, or -1 when the byte is not a valid UTF-8 lead byte.</returns>
		public static int ExpectedSizeFromFirstByte(byte b)
		{
			var x = first[b];

			// Invalid runes, just return 1 for byte, and let higher level pass to print
			if (x == xx)
				return -1;
			if (x == a1)
				return 1;
			return x & 0xf;
		}

		/// <summary>
		/// invalid: size 1                                                                                                                                                                        
		/// </summary>
		const byte xx = 0xF1;
		/// <summary>
		/// a1CII: size 1                                                                                                                                                                          
		/// </summary>
		const byte a1 = 0xF0;
		/// <summary>
		/// accept 0, size 2                                                                                                                                                                       
		/// </summary>
		const byte s1 = 0x02;
		/// <summary>
		/// accept 1, size 3                                                                                                                                                                       
		/// </summary>
		const byte s2 = 0x13;
		/// <summary>
		/// accept 0, size 3                                                                                                                                                                       
		/// </summary>
		const byte s3 = 0x03;
		/// <summary>
		/// accept 2, size 3                                                                                                                                                                       
		/// </summary>
		const byte s4 = 0x23;
		/// <summary>
		/// accept 3, size 4                                                                                                                                                                       
		/// </summary>
		const byte s5 = 0x34;
		/// <summary>
		/// accept 0, size 4                                                                                                                                                                       
		/// </summary>
		const byte s6 = 0x04;
		/// <summary>
		/// accept 4, size 4                                                                                                                                                                       
		/// </summary>
		const byte s7 = 0x44;

		static byte[] first = new byte[256]{
			//   1   2   3   4   5   6   7   8   9   A   B   C   D   E   F                                                                                                                                          
            a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, // 0x00-0x0F                                                                                                                            
            a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1,a1, a1, a1, a1, a1, // 0x10-0x1F                                                                                                                             
            a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, // 0x20-0x2F                                                                                                                            
            a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, // 0x30-0x3F                                                                                                                            
            a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, // 0x40-0x4F                                                                                                                            
            a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, // 0x50-0x5F                                                                                                                            
            a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, // 0x60-0x6F                                                                                                                            
            a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, a1, // 0x70-0x7F                                                                                                                            

            //   1   2   3   4   5   6   7   8   9   A   B   C   D   E   F                                                                                                                                          
            xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, // 0x80-0x8F                                                                                                                            
            xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, // 0x90-0x9F                                                                                                                            
            xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, // 0xA0-0xAF                                                                                                                            
            xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, // 0xB0-0xBF                                                                                                                            
            xx, xx, s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, // 0xC0-0xCF                                                                                                                            
            s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, s1, // 0xD0-0xDF                                                                                                                            
            s2, s3, s3, s3, s3, s3, s3, s3, s3, s3, s3, s3, s3, s4, s3, s3, // 0xE0-0xEF                                                                                                                            
            s5, s6, s6, s6, s7, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, xx, // 0xF0-0xFF                                                                                                                            
        };

		/// <summary>
		/// The default lowest and highest continuation byte.                                                                                                                                                            
		/// </summary>
		const byte locb = 0x80; // 1000 0000                                                                                                                                                                            
		/// <summary>
		/// 1011 1111                                                                                                                                                                            
		/// </summary>
		const byte hicb = 0xBF;

		struct AcceptRange
		{
			public byte Lo, Hi;
			public AcceptRange(byte lo, byte hi)
			{
				Lo = lo;
				Hi = hi;
			}
		}

		static AcceptRange[] AcceptRanges = new AcceptRange[] {
			new AcceptRange (locb, hicb),
			new AcceptRange (0xa0, hicb),
			new AcceptRange (locb, 0x9f),
			new AcceptRange (0x90, hicb),
			new AcceptRange (locb, 0x8f),
		};

		/// <summary>
		/// Determines whether a byte buffer contains a complete UTF-8 rune.
		/// </summary>
		/// <param name="p">Pointer to the UTF-8 bytes.</param>
		/// <param name="n">The number of available bytes.</param>
		/// <returns><c>true</c> when the bytes form a complete rune or a deterministically invalid sequence; otherwise <c>false</c>.</returns>
		/// <exception cref="ArgumentNullException">Thrown when <paramref name="p"/> is null.</exception>
		public unsafe static bool FullRune(byte* p, int n)
		{
			if (p == null)
				throw new ArgumentNullException(nameof(p));

			if (n == 0)
				return false;
			var x = first[p[0]];
			if (n >= (x & 7))
			{
				// ascii, invalid or valid                                                                                                                                                                      
				return true;
			}
			// must be short or invalid                                                                                                                                                                             
			if (n > 1)
			{
				var accept = AcceptRanges[x >> 4];
				var c = p[1];
				if (c < accept.Lo || accept.Hi < c)
					return true;
				else if (n > 2 && (p[2] < locb || hicb < p[2]))
					return true;
			}
			return false;
		}

	}
}
