USE AliasDb;
GO
UPDATE Users SET Password = 'admin123' WHERE Login = 'admin';
GO