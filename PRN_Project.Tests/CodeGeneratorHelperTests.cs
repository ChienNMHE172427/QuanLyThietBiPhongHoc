using System;
using System.Collections.Generic;
using PRN_Project.Helpers;
using Xunit;

namespace PRN_Project.Tests
{
    public class CodeGeneratorHelperTests
    {
        [Theory]
        [InlineData("công cụ ngồi", "Công Cụ Ngồi")]
        [InlineData("  công   cụ   ngồi  ", "Công Cụ Ngồi")]
        [InlineData("MÁY CHIẾU", "Máy Chiếu")]
        [InlineData("loa", "Loa")]
        [InlineData("   ", "")]
        [InlineData(null, "")]
        public void NormalizeCategoryName_ReturnsExpectedTitleCase(string? input, string expected)
        {
            var actual = CodeGeneratorHelper.NormalizeCategoryName(input);
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void GenerateUniqueCategoryCode_BasicVietnameseAndSingleWordCases()
        {
            var noneTaken = new Func<string, bool>(_ => false);

            Assert.Equal("AN", CodeGeneratorHelper.GenerateUniqueCategoryCode("Âm Nhạc", noneTaken));
            Assert.Equal("CCN", CodeGeneratorHelper.GenerateUniqueCategoryCode("Công Cụ Ngồi", noneTaken));
            Assert.Equal("LOA", CodeGeneratorHelper.GenerateUniqueCategoryCode("Loa", noneTaken));
            Assert.Equal("DC", CodeGeneratorHelper.GenerateUniqueCategoryCode("Đèn Chiếu", noneTaken));
        }

        [Fact]
        public void GenerateUniqueCategoryCode_ExpandsNextLettersOnPrefixCollision()
        {
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MC" };

            // "Máy Chủ" -> initial "MC" collides with "Máy Chiếu", expands to "MAC"
            var code1 = CodeGeneratorHelper.GenerateUniqueCategoryCode("Máy Chủ", c => existing.Contains(c));
            Assert.Equal("MAC", code1);

            // If "MAC" also taken -> expands next word to "MACH"
            existing.Add("MAC");
            var code2 = CodeGeneratorHelper.GenerateUniqueCategoryCode("Máy Chủ", c => existing.Contains(c));
            Assert.Equal("MACH", code2);
        }

        [Fact]
        public void GenerateUniqueCategoryCode_FallsBackToNumericSuffixWhenLettersExhausted()
        {
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "LOA" };
            var code = CodeGeneratorHelper.GenerateUniqueCategoryCode("Loa", c => existing.Contains(c));
            Assert.Equal("LOA2", code);
        }

        [Fact]
        public void BuildNextAssetCode_GeneratesSequentialAndIgnoresLegacyEqCodes()
        {
            Assert.Equal("MC-001", CodeGeneratorHelper.BuildNextAssetCode("MC", Array.Empty<string>()));

            var existing = new[]
            {
                "EQ-P101-PRJ-001",
                "EQ-STO-PRJ-999",
                "MT-099",
                "MC-001",
                "mc-004"
            };
            Assert.Equal("MC-005", CodeGeneratorHelper.BuildNextAssetCode("MC", existing));
        }

        [Theory]
        [InlineData("Alpha", 1, "AL-001")]
        [InlineData("Beta", 301, "BE-301")]
        [InlineData("Delta", 404, "DE-404")]
        [InlineData("Gamma", 12, "GA-012")]
        public void BuildRoomCode_FormatsWithBuildingPrefixAndThreeDigits(string location, int number, string expected)
        {
            Assert.Equal(expected, CodeGeneratorHelper.BuildRoomCode(location, number));
        }

        [Fact]
        public void BuildRoomCode_InvalidLocation_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => CodeGeneratorHelper.BuildRoomCode("Omega", 101));
        }

        [Theory]
        [InlineData("AL-101", true, 101)]
        [InlineData("AL101", true, 101)]
        [InlineData("BE-005", true, 5)]
        [InlineData("INVALID", false, 0)]
        [InlineData(null, false, 0)]
        public void TryExtractRoomNumber_ParsesBothDashedAndLegacyFormats(string? code, bool expectedSuccess, int expectedNumber)
        {
            var ok = CodeGeneratorHelper.TryExtractRoomNumber(code, out int number);
            Assert.Equal(expectedSuccess, ok);
            Assert.Equal(expectedNumber, number);
        }
    }
}
