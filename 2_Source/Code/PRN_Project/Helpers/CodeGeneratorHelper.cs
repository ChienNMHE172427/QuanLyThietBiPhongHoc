using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PRN_Project.Helpers
{
    public static class CodeGeneratorHelper
    {
        private const int MaxCategoryCodeLength = 20;
        private static readonly CultureInfo ViCulture = new("vi-VN");

        /// <summary>
        /// Chuẩn hóa tên danh mục: Trim, gộp khoảng trắng thừa thành 1, viết hoa chữ cái đầu mỗi từ theo văn hóa Việt Nam.
        /// </summary>
        public static string NormalizeCategoryName(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            var collapsed = Regex.Replace(raw.Trim(), @"\s+", " ");
            return ViCulture.TextInfo.ToTitleCase(collapsed.ToLower(ViCulture));
        }

        /// <summary>
        /// Sinh mã danh mục duy nhất từ tên đã chuẩn hóa:
        /// - 1 từ: lấy toàn bộ từ (tối đa 20 ký tự, VD: "Loa" -> "LOA").
        /// - >= 2 từ: lấy chữ cái đầu mỗi từ (VD: "Âm Nhạc" -> "AN").
        /// - Nếu bị trùng theo existsPredicate: mở rộng lần lượt thêm các chữ cái tiếp theo từ các từ,
        ///   nếu hết chữ cái vẫn trùng mới thêm hậu tố số 2, 3...
        /// </summary>
        public static string GenerateUniqueCategoryCode(string normalizedName, Func<string, bool> existsPredicate)
        {
            if (existsPredicate == null)
            {
                throw new ArgumentNullException(nameof(existsPredicate));
            }

            var words = ExtractAsciiAlphanumericWords(normalizedName);
            if (words.Count == 0)
            {
                words.Add("CAT");
            }

            var seenCandidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string baseCandidate;
            if (words.Count == 1)
            {
                baseCandidate = Truncate(words[0], MaxCategoryCodeLength);
                seenCandidates.Add(baseCandidate);
                if (!existsPredicate(baseCandidate))
                {
                    return baseCandidate;
                }
            }
            else
            {
                var takeCounts = words.Select(_ => 1).ToArray();
                baseCandidate = BuildAcronymCandidate(words, takeCounts);
                seenCandidates.Add(baseCandidate);
                if (!existsPredicate(baseCandidate))
                {
                    return baseCandidate;
                }

                // Mở rộng lần lượt các chữ cái tiếp theo trong từng từ (trái -> phải theo từng vòng)
                bool expanded;
                do
                {
                    expanded = false;
                    for (int i = 0; i < words.Count; i++)
                    {
                        if (takeCounts[i] < words[i].Length)
                        {
                            takeCounts[i]++;
                            expanded = true;

                            var candidate = BuildAcronymCandidate(words, takeCounts);
                            if (seenCandidates.Add(candidate) && !existsPredicate(candidate))
                            {
                                return candidate;
                            }
                        }
                    }
                }
                while (expanded);
            }

            // Nếu đã dùng hết toàn bộ chữ cái mà vẫn trùng -> thêm hậu tố số 2, 3...
            int suffixNumber = 2;
            while (true)
            {
                var suffix = suffixNumber.ToString(CultureInfo.InvariantCulture);
                var maxBaseLen = Math.Max(1, MaxCategoryCodeLength - suffix.Length);
                var numberedCandidate = Truncate(baseCandidate, maxBaseLen) + suffix;
                if (!existsPredicate(numberedCandidate))
                {
                    return numberedCandidate;
                }
                suffixNumber++;
            }
        }

        /// <summary>
        /// Sinh mã tài sản kế tiếp theo chuẩn {CategoryCode}-{NNN} (bỏ qua mã cũ không khớp pattern).
        /// </summary>
        public static string BuildNextAssetCode(string categoryCode, IEnumerable<string> existingAssetCodes)
        {
            var normalizedCode = (categoryCode ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(normalizedCode))
            {
                throw new ArgumentException("Mã danh mục không được để trống.", nameof(categoryCode));
            }

            var regex = new Regex($"^{Regex.Escape(normalizedCode)}-(\\d+)$", RegexOptions.IgnoreCase);
            int maxNumber = 0;

            if (existingAssetCodes != null)
            {
                foreach (var code in existingAssetCodes)
                {
                    if (string.IsNullOrWhiteSpace(code))
                    {
                        continue;
                    }

                    var match = regex.Match(code.Trim());
                    if (match.Success && int.TryParse(match.Groups[1].Value, out int num) && num > maxNumber)
                    {
                        maxNumber = num;
                    }
                }
            }

            int next = maxNumber + 1;
            return $"{normalizedCode}-{next:D3}";
        }

        public static string GetBuildingPrefix(string? location)
        {
            return location?.Trim().ToLowerInvariant() switch
            {
                "alpha" => "AL",
                "beta" => "BE",
                "delta" => "DE",
                "gamma" => "GA",
                _ => string.Empty
            };
        }

        public static string BuildRoomCode(string location, int roomNumber)
        {
            var prefix = GetBuildingPrefix(location);
            if (string.IsNullOrEmpty(prefix))
            {
                throw new ArgumentException("Tòa nhà không hợp lệ.", nameof(location));
            }

            return $"{prefix}-{roomNumber:D3}";
        }

        public static bool TryExtractRoomNumber(string? roomCode, out int number)
        {
            number = 0;
            if (string.IsNullOrWhiteSpace(roomCode))
            {
                return false;
            }

            var match = Regex.Match(roomCode.Trim(), @"(\d+)$");
            return match.Success && int.TryParse(match.Groups[1].Value, out number);
        }

        private static List<string> ExtractAsciiAlphanumericWords(string input)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(input))
            {
                return result;
            }

            var rawWords = input.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var rawWord in rawWords)
            {
                var replaced = rawWord.Replace('Đ', 'D').Replace('đ', 'd');
                var decomposed = replaced.Normalize(NormalizationForm.FormD);
                var sb = new StringBuilder();

                foreach (char ch in decomposed)
                {
                    if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                    {
                        continue;
                    }

                    if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))
                    {
                        sb.Append(char.ToUpperInvariant(ch));
                    }
                }

                if (sb.Length > 0)
                {
                    result.Add(sb.ToString());
                }
            }

            return result;
        }

        private static string BuildAcronymCandidate(IReadOnlyList<string> words, IReadOnlyList<int> takeCounts)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < words.Count; i++)
            {
                var len = Math.Min(takeCounts[i], words[i].Length);
                sb.Append(words[i], 0, len);
                if (sb.Length >= MaxCategoryCodeLength)
                {
                    break;
                }
            }

            return Truncate(sb.ToString(), MaxCategoryCodeLength);
        }

        private static string Truncate(string value, int maxLength)
        {
            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }
    }
}
