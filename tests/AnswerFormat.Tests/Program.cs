using System.Text.Json;
using ChsbKiosk.Core.Assist;
using ChsbKiosk.Core.Exam;

// AnswerFormat (practice AI yordam mantig'i) uchun minimal regressiya testlari.
// Core'ni to'g'ridan-to'g'ri sinaydi — Windows kerak emas. Xato bo'lsa, exit code 1.

int failed = 0;
void Check(string name, bool ok)
{
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}");
    if (!ok) failed++;
}

var q = new ExamQuestion
{
    Id = "q1",
    Number = 1,
    TextHtml = "<p>2 + 2 nechaga teng? <img src=\"/media/q1.png\"></p>",
    OptionsHtml = new Dictionary<string, string>
    {
        ["A"] = "3",
        ["B"] = "<b>4</b>",
        ["C"] = "5",
        ["D"] = "6"
    }
};

// 1) HTML -> matn
Check("HtmlToText strips tags", AnswerFormat.HtmlToText("<b>4</b>") == "4");

// 2) matnli so'rov
string prompt = AnswerFormat.BuildTextPrompt(q);
Check("prompt has question", prompt.Contains("2 + 2 nechaga teng?"));
Check("prompt has 'A) 3'", prompt.Contains("A) 3"));
Check("prompt has 'B) 4' (tags stripped)", prompt.Contains("B) 4"));
Check("prompt asks for a single letter", prompt.Contains("Javob (faqat bitta harf"));

// 3) rasm URL'larini topish (data: va takror o'tkaziladi)
var urls = AnswerFormat.CollectImageUrls(q);
Check("collects 1 image url", urls.Count == 1 && urls[0].Url == "/media/q1.png");

// 4) OpenRouter chat completions request: model, message roles, text and image data URL.
const string model = "google/gemini-3.1-flash-lite";
Check("default model is the OpenRouter model ID", AnswerFormat.DefaultModel == model);
string json = AnswerFormat.BuildRequestJson(model, prompt, new[] { ("A varianti", "image/png", "QUJD") });
using var request = JsonDocument.Parse(json);
var body = request.RootElement;
var messages = body.GetProperty("messages");
Check("request has model and token limit", body.GetProperty("model").GetString() == model
    && body.GetProperty("max_tokens").GetInt32() == AnswerFormat.MaxTokens);
Check("system prompt is a system message", messages[0].GetProperty("role").GetString() == "system"
    && messages[0].GetProperty("content").GetString() == AnswerFormat.SystemPrompt);
var parts = messages[1].GetProperty("content");
Check("user message has question text", messages[1].GetProperty("role").GetString() == "user"
    && parts[0].GetProperty("type").GetString() == "text" && parts[0].GetProperty("text").GetString() == prompt);
Check("user message has image label and data URL", parts.GetArrayLength() == 3
    && parts[1].GetProperty("type").GetString() == "text"
    && parts[1].GetProperty("text").GetString() == "Rasm — A varianti"
    && parts[2].GetProperty("type").GetString() == "image_url"
    && parts[2].GetProperty("image_url").GetProperty("url").GetString() == "data:image/png;base64,QUJD");
using var textOnly = JsonDocument.Parse(AnswerFormat.BuildRequestJson(model, prompt, Array.Empty<(string, string, string)>()));
Check("text-only request has one content block", textOnly.RootElement.GetProperty("messages")[1]
    .GetProperty("content").GetArrayLength() == 1);

// 5) Only a single answer letter should show a hint.
Check("parses 'B'", AnswerFormat.ParseAnswerLetter("""{"choices":[{"message":{"content":" B "}}]}""") == "B");
Check("error -> null", AnswerFormat.ParseAnswerLetter("""{"error":{"code":429,"message":"Rate limited"}}""") == null);
Check("no choices -> null", AnswerFormat.ParseAnswerLetter("""{"choices":[]}""") == null);
Check("null content -> null", AnswerFormat.ParseAnswerLetter("""{"choices":[{"message":{"content":null}}]}""") == null);
Check("prose -> null", AnswerFormat.ParseAnswerLetter("""{"choices":[{"message":{"content":"Because the answer is C."}}]}""") == null);
Check("malformed choice -> null", AnswerFormat.ParseAnswerLetter("""{"choices":[null]}""") == null);
Check("garbage -> null", AnswerFormat.ParseAnswerLetter("not json") == null);

Console.WriteLine(failed == 0 ? "\nALL PASS" : $"\n{failed} FAILED");
return failed == 0 ? 0 : 1;
