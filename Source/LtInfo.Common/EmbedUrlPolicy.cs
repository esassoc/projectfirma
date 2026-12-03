/*-----------------------------------------------------------------------
<copyright file="EmbedUrlPolicy.cs" company="Environmental Science Associates">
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
using System;
using System.Collections.Generic;
using System.Linq;

namespace LtInfo.Common
{
    /// <summary>
    /// Which URLs may be shown in an &lt;iframe&gt;.
    ///
    /// Rich text: <see cref="RichTextSanitizer"/> keeps an iframe only when its src passes <see cref="IsAllowed(string)"/>:
    /// an absolute https URL whose host is exactly one of <see cref="AllowedHosts"/> (compared case-insensitively), with
    /// no user info and no port other than 443. There are no wildcards and no subdomain matching. The list is empty, so
    /// every iframe in rich text is removed. To allow embeds from a host, add it here (and a test that pins it); the list
    /// lives in code on purpose, so it can only change through a reviewed deploy.
    ///
    /// Training videos: <see cref="IsHttpsUrl"/> is the looser check for a URL an admin enters to be embedded on the
    /// training page: any absolute https URL, with no user info.
    /// </summary>
    public static class EmbedUrlPolicy
    {
        public static readonly IReadOnlyList<string> AllowedHosts = new string[0];

        private const string HttpsPrefix = "https://";

        /// <summary>True when <paramref name="url"/> may be embedded in rich text. Null, empty and whitespace are not allowed.</summary>
        public static bool IsAllowed(string url)
        {
            return IsAllowed(url, AllowedHosts);
        }

        internal static bool IsAllowed(string url, IReadOnlyCollection<string> allowedHosts)
        {
            if (allowedHosts == null || allowedHosts.Count == 0 || !IsHttpsUrl(url))
            {
                return false;
            }

            // The authority must be exactly an allowed host, optionally with the default port. This refuses user info,
            // percent-encoded hosts and any other port.
            var rest = url.Substring(HttpsPrefix.Length);
            var end = rest.IndexOfAny(new[] { '/', '?', '#' });
            var authority = end < 0 ? rest : rest.Substring(0, end);
            if (authority.EndsWith(":443", StringComparison.Ordinal))
            {
                authority = authority.Substring(0, authority.Length - 4);
            }

            if (!allowedHosts.Contains(authority, StringComparer.OrdinalIgnoreCase))
            {
                return false;
            }

            var uri = new Uri(url, UriKind.Absolute);
            return uri.IsDefaultPort && allowedHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// True when <paramref name="url"/> is an absolute https URL with a host and no user info, and has no whitespace,
        /// control characters or backslashes (a browser reads a backslash as a slash). Null, empty and whitespace are not
        /// allowed; surrounding whitespace is not trimmed.
        /// </summary>
        public static bool IsHttpsUrl(string url)
        {
            if (string.IsNullOrEmpty(url) || !url.StartsWith(HttpsPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (url.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == '\\'))
            {
                return false;
            }

            Uri uri;
            return Uri.TryCreate(url, UriKind.Absolute, out uri)
                   && uri.Scheme == Uri.UriSchemeHttps
                   && !string.IsNullOrEmpty(uri.Host)
                   && string.IsNullOrEmpty(uri.UserInfo);
        }
    }
}
