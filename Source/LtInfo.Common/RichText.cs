/*-----------------------------------------------------------------------
<copyright file="RichText.cs" company="Environmental Science Associates">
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

namespace LtInfo.Common
{
    /// <summary>
    /// Builds the <see cref="HtmlString"/> a view writes unencoded from stored rich text, through
    /// <see cref="RichTextSanitizer"/>. The generated <c>*HtmlString</c> getters on the models wrap the stored column as
    /// is (the generator lives outside this repo), so every place that renders one goes through <c>.ToSafeHtml()</c>, or
    /// <c>.ToSafeDiffHtml()</c> for stored or live htmldiff output. Null stays null.
    /// </summary>
    public static class RichText
    {
        public static HtmlString ToSafeHtml(string html)
        {
            return html == null ? null : new HtmlString(RichTextSanitizer.Sanitize(html));
        }

        public static HtmlString ToSafeHtml(this IHtmlString html)
        {
            return html == null ? null : ToSafeHtml(html.ToHtmlString());
        }

        public static HtmlString ToSafeDiffHtml(string html)
        {
            return html == null ? null : new HtmlString(RichTextSanitizer.SanitizeDiff(html));
        }

        public static HtmlString ToSafeDiffHtml(this IHtmlString html)
        {
            return html == null ? null : ToSafeDiffHtml(html.ToHtmlString());
        }
    }
}
