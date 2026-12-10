using System;
using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Parameters;

namespace D8_Demo.Tool;

public class Tools
{
    /// <summary>
    /// 将十六进制字符串的字节对顺序颠倒
    /// </summary>
    /// <param name="hex"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    public static string ChangeHexPairs(string hex)
    {
        if (hex.Length % 2 != 0) throw new ArgumentException("数据位数不合法");
        var reversedHex = new char[hex.Length];
        var j = 0;
        for (var i = hex.Length - 2; i >= 0; i -= 2)
        {
            reversedHex[j++] = hex[i];
            reversedHex[j++] = hex[i + 1];
        }
        return new string(reversedHex);
    }
    /// <summary>
    /// 将十六进制字符串转换为字节数组
    /// </summary>
    /// <param name="hexStr"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    public static byte[] HexStringToBytes(string hexStr)
    {
        if (string.IsNullOrEmpty(hexStr) || hexStr.Length % 2 != 0)
            throw new ArgumentException("十六进制字符串不能为空且长度为偶数", nameof(hexStr));

        byte[] bytes = new byte[hexStr.Length / 2];
        for (int i = 0; i < hexStr.Length; i += 2)
        {
            if (!byte.TryParse(hexStr.Substring(i, 2), System.Globalization.NumberStyles.HexNumber, null, out byte b))
            {
                throw new ArgumentException($"十六进制字符串包含非法字符：{hexStr.Substring(i, 2)}", nameof(hexStr));
            }

            bytes[i / 2] = b;
        }

        return bytes;
    }

    /// <summary>
    /// 3DES 加密（ECB 模式，无填充）—— 智能卡场景常用
    /// </summary>
    /// <param name="data">8 字节倍数的明文</param>
    /// <param name="key">8 / 16 / 24 字节密钥（8 字节按 KKK 扩展，16 字节按 K1K2K1 扩展）</param>
    /// <returns>密文</returns>
    public static byte[] EncryptEcb(byte[] data, byte[] key) => ProcessEcb(data, key, true);

    /// <summary>
    /// 3DES 解密（ECB 模式，无填充），参数与 <see cref="EncryptEcb"/> 相同
    /// </summary>
    /// <param name="data">8 字节倍数的密文</param>
    /// <param name="key">8 / 16 / 24 字节密钥</param>
    /// <returns>明文</returns>
    public static byte[] DecryptEcb(byte[] data, byte[] key) => ProcessEcb(data, key, false);

    private static byte[] ProcessEcb(byte[] data, byte[] key, bool encrypt)
    {
        if (data.Length % 8 != 0)
            throw new ArgumentException("3DES 数据长度必须为 8 的倍数", nameof(data));

        var engine = new DesEdeEngine();
        engine.Init(encrypt, new KeyParameter(ExpandKey(key)));

        byte[] output = new byte[data.Length];
        for (int i = 0; i < data.Length; i += 8)
            engine.ProcessBlock(data, i, output, i);
        return output;
    }

    /// <summary>
    /// 统一成 24 字节 3DES 密钥：8 字节 → K|K|K，16 字节 → K1|K2|K1
    /// </summary>
    private static byte[] ExpandKey(byte[] key) => key.Length switch
    {
        8 => [..key, ..key, ..key],
        16 => [..key, ..key[..8]],
        24 => key,
        _ => throw new ArgumentException("3DES 密钥长度必须为 8 / 16 / 24 字节", nameof(key))
    };
}
