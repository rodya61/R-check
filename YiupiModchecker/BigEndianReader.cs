using System;
using System.Text;

namespace YiupiModchecker;

internal class BigEndianReader
{
	private readonly byte[] _d;

	private int _p;

	public BigEndianReader(byte[] data)
	{
		_d = data;
		_p = 0;
	}

	public byte ReadU1()
	{
		return _d[_p++];
	}

	public int ReadU2()
	{
		int result = (_d[_p] << 8) | _d[_p + 1];
		_p += 2;
		return result;
	}

	public uint ReadU4()
	{
		int result = (_d[_p] << 24) | (_d[_p + 1] << 16) | (_d[_p + 2] << 8) | _d[_p + 3];
		_p += 4;
		return (uint)result;
	}

	public int ReadI4()
	{
		int result = (_d[_p] << 24) | (_d[_p + 1] << 16) | (_d[_p + 2] << 8) | _d[_p + 3];
		_p += 4;
		return result;
	}

	public float ReadF4()
	{
		byte[] array = new byte[4];
		Array.Copy(_d, _p, array, 0, 4);
		Array.Reverse(array);
		_p += 4;
		return BitConverter.ToSingle(array, 0);
	}

	public long ReadI8()
	{
		long num = ReadI4() & 0xFFFFFFFFu;
		long num2 = ReadI4() & 0xFFFFFFFFu;
		return (num << 32) | num2;
	}

	public double ReadF8()
	{
		byte[] array = new byte[8];
		Array.Copy(_d, _p, array, 0, 8);
		Array.Reverse(array);
		_p += 8;
		return BitConverter.ToDouble(array, 0);
	}

	public byte[] ReadBytes(int n)
	{
		if ((uint)n > (uint)(_d.Length - _p)) throw new System.IO.InvalidDataException("Некорректная длина данных класса.");
		byte[] array = new byte[n];
		Array.Copy(_d, _p, array, 0, n);
		_p += n;
		return array;
	}

	public string ReadUtf8()
	{
		int num = ReadU2();
		string result = Encoding.UTF8.GetString(_d, _p, num);
		_p += num;
		return result;
	}
}
