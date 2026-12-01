using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChsbKiosk.Core.Exam;

namespace ChsbKiosk.Core.Assist;

// Amaliy (practice) AI yordam uchun SOF (platformaga bog'liq bo'lmagan) mantiq:
// so'rov JSON'ini qurish, javob harfini ajratish, HTML -> matn, rasm URL'larini topish.
// Bu Core'da (net10.0) joylashgani uchun testlar uni to'g'ridan-to'g'ri (Windows'siz) sinaydi.
public static class AnswerFormat
{
	public const string SystemPrompt =
		"You help a student PRACTICE multiple-choice questions. "
		+ "You are given a question and four options labelled A, B, C, D (text may be in Uzbek; images may be attached). "
		+ "Work out the best answer and reply with ONLY the single capital letter A, B, C or D. No words, no punctuation.";

	public const string DefaultModel = "google/gemini-3.1-flash-lite";
	public const int MaxTokens = 1024;
	public const int MaxImages = 8;

	public static readonly string[] Keys = { "A", "B", "C", "D" };

	private static readonly Regex ImgSrc = new Regex(
		"<img\\b[^>]*?\\bsrc\\s*=\\s*[\"']([^\"']+)[\"']",
		RegexOptions.IgnoreCase | RegexOptions.Compiled);

	public static string BuildRequestJson(string model, string textPrompt,
		IReadOnlyList<(string Label, string MediaType, string Base64)> images)
	{
		var content = new List<object> { new { type = "text", text = textPrompt } };
		foreach ((string label, string mediaType, string base64) in images)
		{
			content.Add(new { type = "text", text = "Rasm — " + label });
			content.Add(new { type = "image_url", image_url = new { url = $"data:{mediaType};base64,{base64}" } });
		}
		var body = new
		{
			model,
			messages = new object[]
			{
				new { role = "system", content = SystemPrompt },
				new { role = "user", content }
			},
			max_tokens = MaxTokens,
			temperature = 0
		};
		return JsonSerializer.Serialize(body);
	}

	public static string? ParseAnswerLetter(string payload)
	{
		try
		{
			using JsonDocument doc = JsonDocument.Parse(payload);
			JsonElement root = doc.RootElement;
			if (root.ValueKind != JsonValueKind.Object
				|| root.TryGetProperty("error", out _)
				|| !root.TryGetProperty("choices", out JsonElement choices)
				|| choices.ValueKind != JsonValueKind.Array
				|| choices.GetArrayLength() == 0)
			{
				return null;
			}
			JsonElement choice = choices[0];
			if (choice.ValueKind != JsonValueKind.Object
				|| !choice.TryGetProperty("message", out JsonElement message)
				|| message.ValueKind != JsonValueKind.Object
				|| !message.TryGetProperty("content", out JsonElement content)
				|| content.ValueKind != JsonValueKind.String)
			{
				return null;
			}
			string? answer = content.GetString()?.Trim();
			return answer is "A" or "B" or "C" or "D" ? answer : null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	// Savol + variantlardan matnli so'rov tuzadi.
	public static string BuildTextPrompt(ExamQuestion question)
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("Savol:\n").Append(HtmlToText(question.TextHtml)).Append("\n\n");
		foreach (string key in Keys)
		{
			string value = (question.OptionsHtml != null && question.OptionsHtml.TryGetValue(key, out string? html))
				? HtmlToText(html)
				: "";
			sb.Append(key).Append(") ").Append(value).Append('\n');
		}
		sb.Append("\n(Agar quyida rasmlar biriktirilgan bo'lsa, ular savol yoki variantlarga tegishli.)\n");
		sb.Append("Javob (faqat bitta harf: A, B, C yoki D):");
		return sb.ToString();
	}

	// Savol va variantlardagi <img src="..."> larni (yorliq bilan) to'playdi; data: va takror o'tkaziladi.
	public static List<(string Label, string Url)> CollectImageUrls(ExamQuestion question)
	{
		var result = new List<(string, string)>();
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		ExtractInto(result, seen, "savol", question.TextHtml);
		foreach (string key in Keys)
		{
			string? html = (question.OptionsHtml != null && question.OptionsHtml.TryGetValue(key, out string? h)) ? h : null;
			ExtractInto(result, seen, key + " varianti", html);
		}
		return result;
	}

	private static void ExtractInto(List<(string, string)> result, HashSet<string> seen, string label, string? html)
	{
		if (string.IsNullOrEmpty(html))
		{
			return;
		}
		foreach (Match match in ImgSrc.Matches(html))
		{
			string url = System.Net.WebUtility.HtmlDecode(match.Groups[1].Value).Trim();
			if (url.Length == 0 || url.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || !seen.Add(url))
			{
				continue;
			}
			result.Add((label, url));
		}
	}

	public static string HtmlToText(string? html)
	{
		if (string.IsNullOrEmpty(html))
		{
			return "";
		}
		string s = Regex.Replace(html, "(?is)<(script|style)[^>]*>.*?</\\1>", " ");
		s = Regex.Replace(s, "(?i)<br\\s*/?>", "\n");
		s = Regex.Replace(s, "(?i)</(p|div|li|tr|h[1-6])>", "\n");
		s = Regex.Replace(s, "<[^>]+>", " ");
		s = System.Net.WebUtility.HtmlDecode(s);
		s = Regex.Replace(s, "[ \\t]+", " ");
		s = Regex.Replace(s, "\\s*\\n\\s*", "\n");
		return s.Trim();
	}
}
