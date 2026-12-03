-- Drop the legacy PasswordPdfK2SaltHash column from Person. ProjectFirma authenticates through
-- Keystone/Auth0 and never reads or writes this column; it only leaked through PersonSimple JSON.

alter table dbo.Person drop column PasswordPdfK2SaltHash
GO
