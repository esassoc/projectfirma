/*-----------------------------------------------------------------------
<copyright file="RichTextSanitizer.cs" company="Environmental Science Associates">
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
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Ganss.Xss;

namespace LtInfo.Common
{
    /// <summary>
    /// Cleans HTML written with the TinyMCE rich-text editor (custom and Firma pages, field definitions, organization,
    /// performance measure, taxonomy, geospatial area and classification system descriptions, solicitation instructions,
    /// project update settings, release notes, custom notifications, ...) when it is saved and again when it is rendered.
    /// The site renders that HTML unencoded, so this is the one place its allowlist lives.
    ///
    /// Configuration, relative to the library defaults (which already drop script, iframe, object, style, on*
    /// attributes and javascript: URLs):
    ///   - form controls (form, input, button, select, option, textarea and friends) and <c>dialog</c> are removed;
    ///   - inline CSS is limited to the properties the editor writes: alignment, indentation, underline, font family,
    ///     table and image sizing and placement, table borders, cell padding and cell shading. Nothing that positions
    ///     or layers content (position, top, z-index, ...);
    ///   - <c>class</c> is kept only as <c>language-*</c> on <c>pre</c> and <c>code</c>. The site's stylesheets give
    ///     some class names fixed positioning and a high z-index, so an arbitrary class would undo the inline-CSS limit;
    ///   - <c>target</c>, <c>rel</c> and <c>colwidth</c> are kept, and an element with any target gets
    ///     rel="noopener noreferrer";
    ///   - <c>id</c>, <c>name</c> and <c>srcset</c> are removed: ids and names can shadow document properties and
    ///     collide with the site's own ids, and srcset is a URL list;
    ///   - <c>mailto:</c> and <c>tel:</c> links are allowed;
    ///   - <c>data:</c> URLs are refused everywhere except a base64 raster image (png, jpeg, gif, webp) in an
    ///     <c>img</c>, which is how the editor embeds an uploaded image. SVG is excluded: it can carry script;
    ///   - <c>iframe</c> is removed unless <see cref="EmbedUrlPolicy.AllowedHosts"/> lists hosts, and then only an
    ///     iframe whose src passes <see cref="EmbedUrlPolicy.IsAllowed(string)"/> is kept. The list ships empty.
    ///
    /// <see cref="SanitizeDiff"/> cleans htmldiff output, which is built from the project update diff partials with
    /// rich text inside them. It uses the same rules, and also keeps the markup those partials write: their labels, a
    /// few layout styles, the classes in <see cref="DiffPartialClasses"/> (plus Bootstrap grid columns and glyphicons),
    /// and htmldiff's own classes on <c>ins</c> and <c>del</c>.
    ///
    /// One configured instance per policy is shared: HtmlSanitizer is thread-safe once configured.
    /// </summary>
    public static class RichTextSanitizer
    {
        private static readonly Regex InlineRasterImage = new Regex(
            @"^\s*data:image/(png|jpe?g|gif|webp);base64,[A-Za-z0-9+/=\s]+$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// The inline CSS properties the TinyMCE editor writes. The sanitizer expands shorthands such as
        /// text-decoration, padding and border into longhands before checking them, so the longhands are listed.
        /// </summary>
        private static readonly string[] EditorCssProperties =
        {
            "text-align", "text-decoration", "text-decoration-line", "text-decoration-style",
            "text-decoration-color", "width", "min-width", "height", "padding", "padding-top", "padding-right", "padding-bottom",
            "padding-left", "margin-left", "margin-right", "float", "display",
            // Every toolbar except None has the fontfamily button.
            "font-family",
            // Table borders and spacing.
            "border-spacing", "border-top-width", "border-right-width", "border-bottom-width", "border-left-width",
            "border-top-style", "border-right-style", "border-bottom-style", "border-left-style",
            "border-top-color", "border-right-color", "border-bottom-color", "border-left-color",
            "vertical-align", "border-collapse", "border-width", "border-style", "border-color", "background-color"
        };

        /// <summary>Layout styles the project update diff partials write inline (list bullets, nowrap cells, italics, image clipping).</summary>
        private static readonly string[] DiffPartialCssProperties =
        {
            "margin-top", "margin-bottom", "list-style-type", "font-style", "white-space", "overflow", "overflow-x", "overflow-y"
        };

        /// <summary>The classes htmldiff.net writes on the ins and del elements it adds.</summary>
        private static readonly HashSet<string> HtmlDiffClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            "diffins", "diffdel", "diffmod", "mod"
        };

        /// <summary>
        /// The classes the project update diff partials (Views/Shared/ProjectControls/ProjectBasics, ProjectTaxonomy and
        /// DisplayProjectCustomAttributes, the PerformanceMeasureControls and ProjectUpdateDiffControls summaries,
        /// ImageGallery, EntityExternalLinks, EntityNotes, ProjectClassifications, ProjectOrganizationsDetail and
        /// ProjectContactsDetail) and the field-definition labels inside them write, plus the added/deleted markers
        /// HtmlDiffSummary styles and toggles. None of them positions content outside its container.
        /// </summary>
        private static readonly HashSet<string> DiffPartialClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            "row", "pull-right", "text-right", "text-muted", "info", "selected",
            "panel", "panelFirma", "panel-heading", "panelTitle", "panel-body",
            "table", "table-condensed", "table-striped", "table-bordered", "table-responsive", "tableFixHeader",
            "form-group", "form-group-condensed", "input-group", "control-label",
            "summaryLayout", "summaryLayoutUpdateControls", "normalDollars", "systemText", "sectionHeader",
            "project-detail-heading", "projectCustomAttributes", "basicsLayout", "noListStyle",
            "taxonomyRow", "taxonomyBasicsPanelLabel", "taxonomyLink",
            "firma-label-wrapper", "helpicon",
            "filmStrip", "gallery", "img", "icons", "caption", "keyPhotoIcon", "setKeyPhoto", "keyPhotoButtonLabel",
            "added-element", "deleted-element", "added-photo", "deleted-photo"
        };

        /// <summary>Bootstrap 3 grid columns and offsets (col-xs-6, col-sm-offset-2, ...) and glyphicons, which the diff partials also write.</summary>
        private static readonly Regex DiffPartialClassPattern = new Regex(
            @"^(col-(xs|sm|md|lg)-(offset-)?[0-9]{1,2}|glyphicon(-[a-z0-9-]+)?)$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex AllowedClass = new Regex(
            @"^language-[a-z0-9_+-]+$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly HtmlSanitizer RichTextPolicy = Create(false, EmbedUrlPolicy.AllowedHosts);
        private static readonly HtmlSanitizer DiffPolicy = Create(true, EmbedUrlPolicy.AllowedHosts);

        /// <summary>
        /// Returns <paramref name="html"/> with anything that can run script, or restyle the page around it, removed.
        /// Null, empty and whitespace-only input is returned unchanged.
        /// </summary>
        public static string Sanitize(string html)
        {
            return string.IsNullOrWhiteSpace(html) ? html : RichTextPolicy.Sanitize(html);
        }

        /// <summary>
        /// Like <see cref="Sanitize"/>, for htmldiff output: also keeps htmldiff's ins/del classes and the markup the
        /// diff partials write. Null, empty and whitespace-only input is returned unchanged.
        /// </summary>
        public static string SanitizeDiff(string html)
        {
            return string.IsNullOrWhiteSpace(html) ? html : DiffPolicy.Sanitize(html);
        }

        /// <summary>
        /// Builds a policy. <paramref name="embedHosts"/> is <see cref="EmbedUrlPolicy.AllowedHosts"/> in production;
        /// tests pass their own list to exercise the iframe rule.
        /// </summary>
        internal static HtmlSanitizer Create(bool isDiff, IReadOnlyCollection<string> embedHosts)
        {
            var sanitizer = new HtmlSanitizer();

            foreach (var tag in new[] { "form", "input", "button", "select", "option", "optgroup", "textarea", "label", "fieldset", "legend", "dialog" })
            {
                sanitizer.AllowedTags.Remove(tag);
            }
            if (isDiff)
            {
                // The diff partials label each value with @Html.Label / LabelWithSugarFor; without it the diff loses its field names.
                sanitizer.AllowedTags.Add("label");
            }

            var allowEmbeds = embedHosts != null && embedHosts.Count > 0;
            if (allowEmbeds)
            {
                sanitizer.AllowedTags.Add("iframe");
                foreach (var attribute in new[] { "allowfullscreen", "frameborder" })
                {
                    sanitizer.AllowedAttributes.Add(attribute);
                }
            }

            sanitizer.AllowedCssProperties.Clear();
            foreach (var property in isDiff ? EditorCssProperties.Concat(DiffPartialCssProperties) : EditorCssProperties)
            {
                sanitizer.AllowedCssProperties.Add(property);
            }

            foreach (var attribute in new[] { "class", "target", "rel", "colwidth" })
            {
                sanitizer.AllowedAttributes.Add(attribute);
            }

            foreach (var attribute in new[] { "id", "name", "srcset" })
            {
                sanitizer.AllowedAttributes.Remove(attribute);
            }

            foreach (var scheme in new[] { "mailto", "tel", "data" })
            {
                sanitizer.AllowedSchemes.Add(scheme);
            }

            // "data" is allowed above only so this filter gets to decide: an inline raster image in an
            // <img> survives, every other data: URL is dropped. An iframe src must pass the embed policy.
            sanitizer.FilterUrl += (sender, e) =>
            {
                if (IsDataUrl(e.OriginalUrl) && !IsInlineRasterImage(e.Tag?.TagName, e.OriginalUrl))
                {
                    e.SanitizedUrl = null;
                }
                else if (IsTag(e.Tag?.TagName, "IFRAME") && !EmbedUrlPolicy.IsAllowed(e.OriginalUrl, embedHosts))
                {
                    e.SanitizedUrl = null;
                }
            };

            sanitizer.PostProcessNode += (sender, e) =>
            {
                var element = e.Node as IElement;
                if (element == null)
                {
                    return;
                }

                var classes = element.GetAttribute("class");
                if (classes != null)
                {
                    var kept = classes.Split((char[]) null, StringSplitOptions.RemoveEmptyEntries)
                        .Where(c => IsAllowedClass(element.TagName, c, isDiff))
                        .Distinct()
                        .ToArray();
                    if (kept.Length > 0)
                    {
                        element.SetAttribute("class", string.Join(" ", kept));
                    }
                    else
                    {
                        element.RemoveAttribute("class");
                    }
                }

                if (element.HasAttribute("target"))
                {
                    element.SetAttribute("rel", "noopener noreferrer");
                }
            };

            if (allowEmbeds)
            {
                // An iframe whose src was refused (or that never had one) is removed rather than left empty.
                sanitizer.PostProcessDom += (sender, e) =>
                {
                    foreach (var frame in e.Document.QuerySelectorAll("iframe").ToList())
                    {
                        if (!EmbedUrlPolicy.IsAllowed(frame.GetAttribute("src"), embedHosts))
                        {
                            frame.Remove();
                        }
                    }
                };
            }

            return sanitizer;
        }

        private static bool IsAllowedClass(string tagName, string cssClass, bool isDiff)
        {
            // language-*: TinyMCE's codesample writes it on pre, other editors on code.
            if ((IsTag(tagName, "PRE") || IsTag(tagName, "CODE")) && AllowedClass.IsMatch(cssClass))
            {
                return true;
            }
            if (!isDiff)
            {
                return false;
            }
            if ((IsTag(tagName, "INS") || IsTag(tagName, "DEL")) && HtmlDiffClasses.Contains(cssClass))
            {
                return true;
            }
            return DiffPartialClasses.Contains(cssClass) || DiffPartialClassPattern.IsMatch(cssClass);
        }

        private static bool IsTag(string tagName, string expected)
        {
            return string.Equals(tagName, expected, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsDataUrl(string url)
        {
            return url != null && url.TrimStart().StartsWith("data:", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsInlineRasterImage(string tagName, string url)
        {
            return IsTag(tagName, "IMG") && url != null && InlineRasterImage.IsMatch(url);
        }
    }
}
