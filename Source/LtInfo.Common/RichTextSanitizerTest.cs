/*-----------------------------------------------------------------------
<copyright file="RichTextSanitizerTest.cs" company="Environmental Science Associates">
Copyright (c) Environmental Science Associates. All rights reserved.
<author>Environmental Science Associates</author>
</copyright>

<license>
This program is free software: you can redistribute it and/or modify
it under the terms of the GNU Affero General Public License as published by
the Free Software Foundation, either version 3 of the License, or
(at your option) any later version.

This program is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
GNU Affero General Public License <http://www.gnu.org/licenses/> for more details.

Source code is available upon request via <support@sitkatech.com>.
</license>
-----------------------------------------------------------------------*/
using System.Web;
using NUnit.Framework;

namespace LtInfo.Common
{
    /// <summary>
    /// Pins the RichTextSanitizer configuration: what must be removed (script, event handlers, script URLs, non-image
    /// data: URLs, positioning CSS, classes) and what the rich-text editor and the project update diff partials produce
    /// that must survive (formatting, code-block classes, link targets, tables, inline raster images, diff markup).
    /// </summary>
    [TestFixture]
    public class RichTextSanitizerTest
    {
        [Test]
        public void KeepsCssTableBorders()
        {
            var result = RichTextSanitizer.Sanitize(
                "<table style=\"border: 1px solid #000; border-spacing: 2px\"><tbody><tr>" +
                "<td style=\"border-width: 1px; border-style: dashed; border-color: red\">c</td></tr></tbody></table>");

            StringAssert.Contains("border-spacing", result);
            StringAssert.Contains("solid", result);
            StringAssert.Contains("dashed", result);
        }

        [Test]
        public void RemovesDialog()
        {
            var result = RichTextSanitizer.Sanitize("<dialog open style=\"width: 100vw; height: 100vh\">x</dialog><p>ok</p>");

            StringAssert.DoesNotContain("dialog", result);
            StringAssert.Contains("<p>ok</p>", result);
        }

        [Test]
        public void RemovesScriptTags()
        {
            var result = RichTextSanitizer.Sanitize("<p>Hello</p><script>alert(1)</script>");

            Assert.That(result, Is.EqualTo("<p>Hello</p>"));
        }

        [Test]
        public void RemovesStyleElements()
        {
            var result = RichTextSanitizer.Sanitize("<style>body { display: none }</style><p>ok</p>");

            Assert.That(result, Is.EqualTo("<p>ok</p>"));
        }

        [Test]
        public void RemovesEventHandlerAttributes()
        {
            var result = RichTextSanitizer.Sanitize("<img src=\"https://example.com/x.png\" onerror=\"alert(1)\"><p onclick=\"alert(2)\">Hi</p>");

            StringAssert.DoesNotContain("onerror", result);
            StringAssert.DoesNotContain("onclick", result);
            StringAssert.Contains("https://example.com/x.png", result);
            StringAssert.Contains("Hi", result);
        }

        [Test]
        public void RemovesJavascriptUrls()
        {
            var result = RichTextSanitizer.Sanitize("<a href=\"javascript:alert(1)\">click</a><a href=\"JaVaScRiPt:alert(2)\">two</a>");

            StringAssert.DoesNotContain("javascript", result.ToLowerInvariant());
            StringAssert.Contains("click", result);
        }

        [Test]
        public void RemovesIframesAndObjects()
        {
            var result = RichTextSanitizer.Sanitize("<iframe src=\"https://example.com\"></iframe><object data=\"x.swf\"></object><embed src=\"x.swf\"><p>ok</p>");

            Assert.That(result, Is.EqualTo("<p>ok</p>"));
        }

        [Test]
        public void ShipsWithNoEmbedHosts()
        {
            Assert.That(EmbedUrlPolicy.AllowedHosts, Is.Empty, "Allowing an embed host is a reviewed change: update this test with the list");
            var result = RichTextSanitizer.Sanitize("<iframe src=\"https://www.youtube.com/embed/abc\"></iframe><p>ok</p>");

            Assert.That(result, Is.EqualTo("<p>ok</p>"));
        }

        [Test]
        public void KeepsIframesOnlyFromAllowedHostsWhenHostsAreListed()
        {
            var sanitizer = RichTextSanitizer.Create(false, new[] { "www.youtube.com" });

            var allowed = sanitizer.Sanitize("<iframe src=\"https://www.youtube.com/embed/abc\" width=\"560\" height=\"315\" allowfullscreen=\"\"></iframe>");
            StringAssert.Contains("<iframe src=\"https://www.youtube.com/embed/abc\"", allowed);

            foreach (var refused in new[]
            {
                "<iframe src=\"http://www.youtube.com/embed/abc\"></iframe>",
                "<iframe src=\"https://www.youtube.com.example.com/embed/abc\"></iframe>",
                "<iframe src=\"https://www.youtube.com@example.com/embed/abc\"></iframe>",
                "<iframe src=\"https://www.youtube.com:8443/embed/abc\"></iframe>",
                "<iframe src=\"javascript:alert(1)\"></iframe>",
                "<iframe srcdoc=\"&lt;script&gt;alert(1)&lt;/script&gt;\"></iframe>",
                "<iframe></iframe>"
            })
            {
                var result = sanitizer.Sanitize(refused + "<p>ok</p>");
                Assert.That(result, Is.EqualTo("<p>ok</p>"), refused);
            }
        }

        [Test]
        public void RemovesFormControls()
        {
            var result = RichTextSanitizer.Sanitize(
                "<form action=\"https://example.com/collect\"><label>Password</label><input name=\"p\"><select><option>a</option></select><textarea></textarea><button>Sign in</button></form><p>ok</p>");

            Assert.That(result, Is.EqualTo("<p>ok</p>"));
        }

        [Test]
        public void KeepsOnlyEditorCssProperties()
        {
            var result = RichTextSanitizer.Sanitize(
                "<p style=\"position: fixed; top: 0; z-index: 2147483647; text-align: center\">x</p><td style=\"min-width: 25px; background: red\">y</td>");

            StringAssert.DoesNotContain("position", result);
            StringAssert.DoesNotContain("z-index", result);
            StringAssert.DoesNotContain("background", result);
            StringAssert.Contains("text-align: center", result);
        }

        [Test]
        public void KeepsTinyMceTableAndImageStyles()
        {
            const string html =
                "<p style=\"padding-left: 40px\">indented</p>" +
                "<table style=\"border-collapse: collapse; width: 100%\" border=\"1\"><tbody><tr><td style=\"width: 50%\">a</td></tr></tbody></table>" +
                "<img style=\"display: block; margin-left: auto; margin-right: auto\" src=\"https://example.com/x.png\">";

            var result = RichTextSanitizer.Sanitize(html);

            Assert.That(result, Is.EqualTo(html));
        }

        [Test]
        public void KeepsTinyMceFontFamily()
        {
            var result = RichTextSanitizer.Sanitize("<p><span style=\"font-family: 'courier new', courier, monospace;\">mono</span></p>");

            StringAssert.Contains("font-family", result);
            StringAssert.Contains("courier", result);
        }

        [TestCase("<a href=\"data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==\">x</a>")]
        [TestCase("<a href=\"data:image/png;base64,iVBORw0KGgo=\">x</a>")]
        [TestCase("<img src=\"data:image/svg+xml;base64,PHN2ZyBvbmxvYWQ9YWxlcnQoMSk+\">")]
        [TestCase("<img src=\"data:text/html,<script>alert(1)</script>\">")]
        public void RemovesDataUrlsThatAreNotInlineRasterImages(string html)
        {
            var result = RichTextSanitizer.Sanitize(html);

            StringAssert.DoesNotContain("data:", result.ToLowerInvariant());
        }

        [Test]
        public void KeepsInlineRasterImages()
        {
            const string src = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

            var result = RichTextSanitizer.Sanitize(string.Format("<img src=\"{0}\" alt=\"pixel\">", src));

            StringAssert.Contains(src, result);
        }

        [Test]
        public void KeepsInlineRasterImagesLongerThanTheUriLimit()
        {
            // System.Uri refuses strings over 65,519 characters; the rich-text editor's pasted images are often larger.
            var src = "data:image/jpeg;base64," + new string('A', 70000);

            var result = RichTextSanitizer.Sanitize(string.Format("<img src=\"{0}\">", src));

            StringAssert.Contains(src, result);
        }

        [Test]
        public void KeepsEditorFormatting()
        {
            const string html =
                "<h2>Title</h2>" +
                "<p style=\"text-align: center\"><strong>bold</strong> <em>italic</em> <s>strike</s> <sup>1</sup> <sub>2</sub></p>" +
                "<ul><li>one</li></ul><ol><li>two</li></ol>" +
                "<blockquote><p>quote</p></blockquote>" +
                "<hr>" +
                "<pre><code class=\"language-csharp\">var x = 1;</code></pre>" +
                "<table><caption>c</caption><tbody><tr><th colspan=\"2\">h</th></tr><tr><td>a</td><td>b</td></tr></tbody></table>";

            var result = RichTextSanitizer.Sanitize(html);

            Assert.That(result, Is.EqualTo(html));
        }

        [Test]
        public void KeepsRelativeLinksAndImages()
        {
            const string html = "<p><a href=\"/Project/Detail/12\">project</a><img src=\"/FileResource/DisplayResource/0b6a7f0e\" alt=\"photo\"></p>";

            Assert.That(RichTextSanitizer.Sanitize(html), Is.EqualTo(html));
        }

        [Test]
        public void KeepsLinksWithTargetAndMailto()
        {
            const string html =
                "<p><a href=\"https://example.com/\" target=\"_blank\" rel=\"noopener noreferrer\">site</a> " +
                "<a href=\"mailto:help@example.com\">mail</a> <a href=\"tel:+15555550100\">call</a></p>";

            var result = RichTextSanitizer.Sanitize(html);

            Assert.That(result, Is.EqualTo(html));
        }

        [TestCase("<a href=\"https://example.com/\" target=\"_BLANK\" rel=\"opener\">x</a>")]
        [TestCase("<a href=\"https://example.com/\" target=\"help\">x</a>")]
        public void AddsNoopenerToEveryTargetedLink(string html)
        {
            var result = RichTextSanitizer.Sanitize(html);

            StringAssert.Contains("rel=\"noopener noreferrer\"", result);
            StringAssert.DoesNotContain("\"opener\"", result);
        }

        [Test]
        public void DropsClassesOtherThanCodeLanguage()
        {
            var result = RichTextSanitizer.Sanitize(
                "<a class=\"spinner-container\" href=\"https://example.com/\">Sign in</a>" +
                "<pre class=\"overlay language-sql\"><code class=\"language-sql modal-backdrop\">select 1</code></pre>" +
                "<p class=\"language-sql\">x</p><span class=\"diffins\">y</span><ins class=\"diffins\">z</ins>");

            Assert.That(result, Is.EqualTo(
                "<a href=\"https://example.com/\">Sign in</a><pre class=\"language-sql\"><code class=\"language-sql\">select 1</code></pre><p>x</p><span>y</span><ins>z</ins>"));
        }

        [Test]
        public void KeepsTinyMceCodeSampleClass()
        {
            const string html = "<pre class=\"language-csharp\">var x = 1;</pre>";

            Assert.That(RichTextSanitizer.Sanitize(html), Is.EqualTo(html));
        }

        [Test]
        public void KeepsTinyMceUnderline()
        {
            var result = RichTextSanitizer.Sanitize("<p><span style=\"text-decoration: underline;\">text</span></p>");

            StringAssert.Contains("text-decoration", result);
            StringAssert.Contains("underline", result);
        }

        [Test]
        public void KeepsTableCellShading()
        {
            const string html = "<table><tbody><tr><td style=\"background-color: rgba(236, 240, 241, 1)\">shaded</td></tr></tbody></table>";

            var result = RichTextSanitizer.Sanitize(html);

            StringAssert.Contains("background-color", result);
            StringAssert.Contains("shaded", result);
        }

        [Test]
        public void KeepsTinyMceTableCellPadding()
        {
            const string html = "<table><tbody><tr><td style=\"padding: 8px\">padded</td></tr></tbody></table>";

            var result = RichTextSanitizer.Sanitize(html);

            Assert.That(result, Is.EqualTo(html));
        }

        [Test]
        public void DropsIdNameAndSrcset()
        {
            var result = RichTextSanitizer.Sanitize(
                "<div id=\"dropdown-host\"><a name=\"cookie\" href=\"https://example.com/\">x</a>" +
                "<img src=\"https://example.com/a.png\" srcset=\"https://example.com/a.png 1x, data:image/svg+xml;base64,PHN2Zy8+ 2x\" alt=\"a\"></div>");

            Assert.That(result, Is.EqualTo("<div><a href=\"https://example.com/\">x</a><img src=\"https://example.com/a.png\" alt=\"a\"></div>"));
        }

        [Test]
        public void KeepsTextAttributesThatStartWithData()
        {
            var result = RichTextSanitizer.Sanitize("<img src=\"https://example.com/chart.png\" alt=\"Data: monthly rainfall\" title=\"data: 2026\">");

            StringAssert.Contains("alt=\"Data: monthly rainfall\"", result);
            StringAssert.Contains("title=\"data: 2026\"", result);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void ReturnsBlankInputUnchanged(string html)
        {
            Assert.That(RichTextSanitizer.Sanitize(html), Is.EqualTo(html));
            Assert.That(RichTextSanitizer.SanitizeDiff(html), Is.EqualTo(html));
        }

        [Test]
        public void KeepsPlainTextReadable()
        {
            var result = RichTextSanitizer.Sanitize("My map won't load & I see an error");

            Assert.That(result, Is.EqualTo("My map won't load &amp; I see an error"));
        }

        [Test]
        public void IsIdempotent()
        {
            const string html = "<p style=\"text-align: center\"><a href=\"https://example.com/\" target=\"_blank\">x</a> &amp; <img src=\"/a.png\" alt=\"a\"></p>";

            var once = RichTextSanitizer.Sanitize(html);

            Assert.That(RichTextSanitizer.Sanitize(once), Is.EqualTo(once));
        }

        // htmldiff.net 1.3 (ProjectFirma.Web's diff library) wraps changes in <ins>/<del> with these classes, and leaves
        // its "<ins class='mod'>" wrapper for formatting changes unclosed.
        [Test]
        public void DiffKeepsHtmlDiffClassesOnInsAndDel()
        {
            var result = RichTextSanitizer.SanitizeDiff(
                "<p>a <del class='diffmod'>old</del><ins class='diffmod'>new</ins> <ins class='diffins'>added</ins> <del class='diffdel'>gone</del> <ins class='mod'><strong>b</strong></p>");

            StringAssert.Contains("<del class=\"diffmod\">old</del>", result);
            StringAssert.Contains("<ins class=\"diffmod\">new</ins>", result);
            StringAssert.Contains("<ins class=\"diffins\">added</ins>", result);
            StringAssert.Contains("<del class=\"diffdel\">gone</del>", result);
            StringAssert.Contains("<ins class=\"mod\"><strong>b</strong></ins>", result);
        }

        [Test]
        public void DiffDropsHtmlDiffClassesOnOtherElements()
        {
            var result = RichTextSanitizer.SanitizeDiff("<span class=\"diffins\">a</span><div class=\"mod\">b</div>");

            Assert.That(result, Is.EqualTo("<span>a</span><div>b</div>"));
        }

        [Test]
        public void DiffKeepsThePartialsMarkup()
        {
            const string html =
                "<div class=\"panel panelFirma\"><div class=\"panel-heading panelTitle\"><h2>Basics</h2></div><div class=\"panel-body\">" +
                "<div class=\"row\"><div class=\"col-xs-5\"><div class=\"firma-label-wrapper\" style=\"display: inline-block\"><label style=\"display: inline\">Name</label></div></div>" +
                "<div class=\"col-xs-7 systemText\">value</div><div class=\"col-sm-5 col-sm-offset-2 taxonomyBasicsPanelLabel\">x</div></div>" +
                "<table class=\"summaryLayout table table-condensed table-striped\"><tbody><tr class=\"deleted-element\">" +
                "<td style=\"text-align: left; white-space: nowrap\"><span class=\"normalDollars added-element\">100</span></td></tr></tbody></table>" +
                "<ul style=\"list-style-type: none; padding-left: 0; margin-left: 0\"><li><span class=\"glyphicon glyphicon-star\"></span><span style=\"font-style: italic\">a</span></li></ul>" +
                "<p style=\"margin-top: 10px\">x</p></div></div>";

            var result = RichTextSanitizer.SanitizeDiff(html);

            Assert.That(result, Is.EqualTo(html));
        }

        [Test]
        public void DiffStillRemovesScriptUnknownClassesAndPositioning()
        {
            var result = RichTextSanitizer.SanitizeDiff(
                "<div class=\"row modal-backdrop navbar-fixed-top\" style=\"position: fixed; z-index: 9999; margin-top: 1px\" onclick=\"alert(1)\">x</div>" +
                "<script>alert(2)</script><style>body { display: none }</style><button class=\"helpicon\">?</button><form><input></form>");

            Assert.That(result, Is.EqualTo("<div class=\"row\" style=\"margin-top: 1px\">x</div>"));
        }

        [Test]
        public void DiffKeepsOverflowButOnlyInDiffs()
        {
            const string html = "<li style=\"overflow: hidden\">x</li>";

            StringAssert.Contains("overflow", RichTextSanitizer.SanitizeDiff(html));
            StringAssert.DoesNotContain("overflow", RichTextSanitizer.Sanitize(html));
        }

        [Test]
        public void RichTextHelpersSanitizeAndKeepNull()
        {
            Assert.That(RichText.ToSafeHtml((string) null), Is.Null);
            Assert.That(((HtmlString) null).ToSafeHtml(), Is.Null);
            Assert.That(RichText.ToSafeDiffHtml((string) null), Is.Null);

            Assert.That(new HtmlString("<p onclick=\"x()\">a</p><script>b()</script>").ToSafeHtml().ToHtmlString(), Is.EqualTo("<p>a</p>"));
            Assert.That(RichText.ToSafeHtml("<p class=\"row\">a</p>").ToHtmlString(), Is.EqualTo("<p>a</p>"));
            Assert.That(new HtmlString("<p class=\"row\">a</p><script>b()</script>").ToSafeDiffHtml().ToHtmlString(), Is.EqualTo("<p class=\"row\">a</p>"));
        }
    }
}
