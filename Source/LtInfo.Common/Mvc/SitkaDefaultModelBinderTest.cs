/*-----------------------------------------------------------------------
<copyright file="SitkaDefaultModelBinderTest.cs" company="Environmental Science Associates">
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
using System.Collections.Specialized;
using System.Globalization;
using System.Web;
using System.Web.Mvc;
using NUnit.Framework;

namespace LtInfo.Common.Mvc
{
    [TestFixture]
    public class SitkaDefaultModelBinderTest
    {
        private const string FieldName = "PageContent";

        private static object BindHtmlString(string postedValue)
        {
            var form = new NameValueCollection { { FieldName, postedValue } };
            var bindingContext = new ModelBindingContext
            {
                ModelName = FieldName,
                ModelMetadata = ModelMetadataProviders.Current.GetMetadataForType(null, typeof(HtmlString)),
                ValueProvider = new NameValueCollectionValueProvider(form, CultureInfo.InvariantCulture)
            };
            return new SitkaDefaultModelBinder().BindModel(new ControllerContext(), bindingContext);
        }

        [Test]
        public void SanitizesPostedRichText()
        {
            var result = BindHtmlString("<p style=\"text-align: center; position: fixed\" onclick=\"alert(1)\">Hello</p><script>alert(2)</script>");

            Assert.That(result, Is.InstanceOf<HtmlString>());
            Assert.That(((HtmlString) result).ToHtmlString(), Is.EqualTo("<p style=\"text-align: center\">Hello</p>"));
        }

        [Test]
        public void KeepsEditorMarkup()
        {
            const string html = "<h2>Title</h2><p><strong>bold</strong> <a href=\"https://example.com/\" target=\"_blank\" rel=\"noopener noreferrer\">link</a></p>";

            var result = BindHtmlString(html);

            Assert.That(((HtmlString) result).ToHtmlString(), Is.EqualTo(html));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("<script>alert(1)</script>")]
        [TestCase("<iframe src=\"https://example.com\"></iframe>")]
        public void BindsBlankOrFullyRemovedContentAsNull(string postedValue)
        {
            Assert.That(BindHtmlString(postedValue), Is.Null);
        }
    }
}
