USE AliasDb;
GO
ALTER TABLE Users ADD Role NVARCHAR(20) NOT NULL DEFAULT 'User';
GO
UPDATE Users SET Role = 'Admin' WHERE Login = 'admin';
GO