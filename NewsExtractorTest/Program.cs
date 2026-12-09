
using SocialWebIntelligence.Infrastructure.Collectors.Websites;
using System.Text.Json;

// Sample news article HTML.
// This simulates the structure returned by a news website.
var html = """
<html>
<head>
    <title>Technology News</title>

    <meta property="og:title"
          content="New Technology Announced" />

    <meta property="og:description"
          content="A new technology has been announced." />

    <meta property="og:image"
          content="/images/news.jpg" />

    <meta name="author"
          content="John Smith" />

    <meta property="article:published_time"
          content="2026-12-09T08:00:00Z" />
</head>

<body>
    <article>
        <h1>New Technology Announced</h1>

        <p>A new technology has been announced today.</p>

        <p>The development could change the industry.</p>
    </article>
</body>
</html>
""";

// Create the extractor.
var extractor = new NewsInformationExtractor();

// Extract information from the sample HTML.
var result = extractor.Extract(
    html,
    "https://example.com/news/technology");

// Display extracted information.
Console.WriteLine("NEWS EXTRACTION RESULT");
Console.WriteLine("======================");

Console.WriteLine(
    JsonSerializer.Serialize(
        result,
        new JsonSerializerOptions
        {
            WriteIndented = true
        }));
