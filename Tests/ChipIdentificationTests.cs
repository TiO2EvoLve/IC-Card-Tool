using System.Collections.Generic;
using System.Linq;
using D8_Demo.Models;
using D8_Demo.Service.Chip;
using Xunit;

namespace D8_Demo.Tests;

public class ChipIdentificationTests
{
    private static readonly CardSnapshot Card = new(1, "8", "20", "1234");
    private readonly List<string> _calls = [];

    // 在序列号中也放入 0090，防止通过搜索整串响应误判。
    private static string Response(string code) =>
        $"9F7F2A{code}1280FFFFFFFFFFFF5024C7009026C818FFFF" +
        "000100020003000400051122334400060007556677889000";

    private ChipInfo Identify(string? response, bool readerSuccess = true, bool? fmcosSuccess = null)
    {
        string? Send(string command)
        {
            _calls.Add(command);
            return response;
        }
        var service = new ChipIdentificationService(Send,
            new Reader(CardVendor.Fmcos, _calls, fmcosSuccess ?? readerSuccess),
            new Reader(CardVendor.Hycos, _calls, readerSuccess));
        return service.Identify(Card);
    }

    [Theory]
    [InlineData("0090", CardVendor.Fmcos, "复旦微电子")]
    [InlineData("009d", CardVendor.Hycos, "华翼微电子")]
    [InlineData("0081", CardVendor.Other, "华大半导体-华大")]
    [InlineData("008c", CardVendor.Other, "清华同方微电子")]
    [InlineData("abcd", CardVendor.Other, "未知厂商")]
    public void RoutesByManufacturerOnly(string code, CardVendor expected, string name)
    {
        var result = Identify(Response(code));
        Assert.Equal(expected, result.Vendor);
        Assert.Equal(name, result.FactoryInfo?.Manufacturer);
        Assert.Equal(code.ToUpperInvariant(), result.FactoryInfo?.ManufacturerCode);
        Assert.Equal(expected == CardVendor.Other ? ["80CA9F7F00"] :
            new[] { "80CA9F7F00", expected.ToString() }, _calls);
    }

    [Theory]
    [InlineData("0090", CardVendor.Fmcos)]
    [InlineData("009D", CardVendor.Hycos)]
    public void FailedModelReadPreservesManufacturer(string code, CardVendor expected)
    {
        var result = Identify(Response(code), false);
        Assert.Equal(expected, result.Vendor);
        Assert.Null(result.Model);
        Assert.NotNull(result.FactoryInfo);
        Assert.Equal(new[] { "80CA9F7F00", expected.ToString() }, _calls);
    }

    [Theory]
    [InlineData(null, false, true, CardVendor.Fmcos)]
    [InlineData("6D00", true, true, CardVendor.Hycos)]
    [InlineData("6D00", false, true, CardVendor.Fmcos)]
    [InlineData("6D00", false, false, CardVendor.Unknown)]
    [InlineData("9000", false, true, CardVendor.Fmcos)]
    [InlineData("9F7F2A00909000", false, true, CardVendor.Fmcos)]
    public void FailedCplcFallsBackToFmcosAfterHycos(string? response, bool hycosSuccess, bool fmcosSuccess, CardVendor expected)
    {
        var result = Identify(response, hycosSuccess, fmcosSuccess);
        Assert.Equal(expected, result.Vendor);
        Assert.Null(result.FactoryInfo);
        Assert.Equal(hycosSuccess ? ["80CA9F7F00", "Hycos"] :
            new[] { "80CA9F7F00", "Hycos", "Fmcos" }, _calls);
    }

    [Fact]
    public void ParsesAllFieldsWithoutLosingZerosOrSplittingEquipmentIds()
    {
        var response = Response("0090");
        var fields = CplcInfo.Parse(response)!.Fields;
        Assert.Equal(18, fields.Count);
        Assert.Equal(response[6..^4], string.Concat(fields.Select(f => f.Value)));
        Assert.Equal("C7009026", fields[6].Value);
        Assert.Equal("11223344", fields[14].Value);
        Assert.Equal("0006", fields[15].Value);
        Assert.Equal("55667788", fields[17].Value);
    }

    [Fact]
    public void ReadsDocumentExampleWithPadding()
    {
        var sample = "9F7F2A00901280FFFFFFFFFFFF5024C7578E26C818FFFF" + new string('0', 48) + "9000";
        var result = Identify(sample);
        Assert.Equal(CardVendor.Fmcos, result.Vendor);
        Assert.Equal("C7578E26", result.FactoryInfo!.Fields[6].Value);
        Assert.Equal("00000000", result.FactoryInfo.Fields[17].Value);
    }

    [Fact]
    public void RejectsInvalidTagLengthStatusHexAndTrailingData()
    {
        var valid = Response("0090");
        Assert.Null(CplcInfo.Parse("9F70" + valid[4..]));
        Assert.Null(CplcInfo.Parse("9F7F28" + valid[6..]));
        Assert.Null(CplcInfo.Parse(valid[..^4] + "6A82"));
        Assert.Null(CplcInfo.Parse(valid[..30] + "Z" + valid[31..]));
        Assert.Null(CplcInfo.Parse(valid[..^4] + "ABCD9000"));
    }

    private sealed class Reader(CardVendor vendor, List<string> calls, bool success) : IChipReader
    {
        public CardVendor Vendor => vendor;

        public ChipInfo? TryRead(CardSnapshot card)
        {
            calls.Add(Vendor.ToString());
            return success ? new ChipInfo(Vendor) { Model = "Test", RawResponse = "01029000" } : null;
        }
    }
}
