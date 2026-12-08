/*-----------------------------------------------------------------------
<copyright file="GeospatialArea.cs" company="Tahoe Regional Planning Agency and Environmental Science Associates">
Copyright (c) Tahoe Regional Planning Agency and Environmental Science Associates. All rights reserved.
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

namespace ProjectFirmaModels.Models
{
    public partial class GeospatialArea : IFirmaPage, IAuditableEntity
    {

        public fGeoServerGeospatialAreaAreasContainingProjectLocation_Result
            MakefGeoServerGeospatialAreaAreasContainingProjectLocation()
        {
            return new fGeoServerGeospatialAreaAreasContainingProjectLocation_Result(this.GeospatialAreaID, this.GeospatialAreaID, this.GeospatialAreaShortName, this.GeospatialAreaTypeID);
        }

        public string GetDisplayName() => GeospatialAreaShortName;

        public string GetAuditDescriptionString() => GeospatialAreaName;

        public HtmlString GetFirmaPageContentHtmlString() => LtInfo.Common.RichText.ToSafeHtml(GeospatialAreaDescriptionContentHtmlString);

        public string GetFirmaPageDisplayName() => GeospatialAreaName;

        public bool HasPageContent() => !string.IsNullOrWhiteSpace(GeospatialAreaDescriptionContent);
    }
}
