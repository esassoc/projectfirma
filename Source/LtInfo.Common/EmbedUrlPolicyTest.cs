/*-----------------------------------------------------------------------
<copyright file="EmbedUrlPolicyTest.cs" company="Environmental Science Associates">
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
using NUnit.Framework;

namespace LtInfo.Common
{
    [TestFixture]
    public class EmbedUrlPolicyTest
    {
        private static readonly string[] TestHosts = { "player.example.org" };

        [Test]
        public void AllowsNothingWhileTheListIsEmpty()
        {
            Assert.That(EmbedUrlPolicy.AllowedHosts, Is.Empty);
            Assert.That(EmbedUrlPolicy.IsAllowed("https://www.youtube.com/embed/abc"), Is.False);
        }

        [TestCase("https://player.example.org/video/1")]
        [TestCase("https://PLAYER.example.org/video/1")]
        [TestCase("https://player.example.org:443/video/1")]
        [TestCase("https://player.example.org")]
        [TestCase("https://player.example.org?x=1")]
        public void AllowsAListedHostOverHttps(string url)
        {
            Assert.That(EmbedUrlPolicy.IsAllowed(url, TestHosts), Is.True, url);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("http://player.example.org/video/1")]
        [TestCase("//player.example.org/video/1")]
        [TestCase("/video/1")]
        [TestCase("https://player.example.org.evil.example/video/1")]
        [TestCase("https://evil.player.example.org/video/1")]
        [TestCase("https://player.example.org@evil.example/video/1")]
        [TestCase("https://user@player.example.org/video/1")]
        [TestCase("https://player.example.org:8443/video/1")]
        [TestCase("https://player%2Eexample.org/video/1")]
        [TestCase("https://player.example.org\\@evil.example/")]
        [TestCase(" https://player.example.org/video/1")]
        [TestCase("https://player.example.org/vid eo")]
        [TestCase("javascript:alert(1)")]
        [TestCase("data:text/html,<script>alert(1)</script>")]
        public void RefusesAnythingElse(string url)
        {
            Assert.That(EmbedUrlPolicy.IsAllowed(url, TestHosts), Is.False, url ?? "null");
        }

        [TestCase("https://www.youtube.com/embed/abc")]
        [TestCase("https://player.vimeo.com/video/123?h=4")]
        [TestCase("HTTPS://example.com")]
        public void IsHttpsUrlAcceptsAbsoluteHttpsUrls(string url)
        {
            Assert.That(EmbedUrlPolicy.IsHttpsUrl(url), Is.True, url);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("http://www.youtube.com/embed/abc")]
        [TestCase("javascript:alert(1)")]
        [TestCase("JavaScript://example.com/%0Aalert(1)")]
        [TestCase("data:text/html;base64,PHNjcmlwdD4=")]
        [TestCase("vbscript:msgbox(1)")]
        [TestCase("//www.youtube.com/embed/abc")]
        [TestCase("/Content/Training/video.mp4")]
        [TestCase("https://")]
        [TestCase("https://user:pass@example.com/")]
        [TestCase(" https://www.youtube.com/embed/abc")]
        [TestCase("https://www.youtube.com/embed/abc\n")]
        [TestCase("https:\\\\example.com")]
        public void IsHttpsUrlRefusesEverythingElse(string url)
        {
            Assert.That(EmbedUrlPolicy.IsHttpsUrl(url), Is.False, url ?? "null");
        }
    }
}
