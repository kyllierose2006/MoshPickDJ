-- =============================================

IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = 'MoshPickDB')
BEGIN
    CREATE DATABASE MoshPickDB;
END
GO

USE MoshPickDB;
GO


IF NOT EXISTS (SELECT * FROM sysobjects WHERE name = 'Songs' AND xtype = 'U')
BEGIN
    CREATE TABLE Songs (
        Id UNIQUEIDENTIFIER PRIMARY KEY,      -- Guid in C#
        Title NVARCHAR(100) NOT NULL,         -- Song Title
        Artist NVARCHAR(100) NOT NULL,        -- Artist Name
        Album NVARCHAR(100),                  -- Album Name (Optional)
        FilePath NVARCHAR(500),               -- Path to MP3 on disk
        DurationSeconds INT DEFAULT 0         -- Length in seconds
    );
END
GO

USE MoshPickDB;
GO

-- This command adds your specific song to the database
-- I automatically cleaned the "SpotiDownloader" text from the title for you
INSERT INTO Songs (Id, Title, Artist, Album, FilePath, DurationSeconds)
VALUES 
(
    NEWID(), 
    'Highway to Hell',      -- Cleaned Title
    'AC/DC',                             -- Artist
    'Unknown Album',                         -- Default Album
    'C:\Users\My PC\source\repos\MoshPickDJ\music\Highway to Hell.mp3', -- Your real path
    208                                      -- Duration (Approx placeholder, app will update on play)
);
GO

-- 4. Example SEARCH Command
-- This matches the Search() method in your C# code
-- The @q parameter represents the user's search text
DECLARE @q NVARCHAR(100) = '%I Just%'; -- Example search term
SELECT * FROM Songs 
WHERE Title LIKE @q OR Artist LIKE @q;
GO

DELETE FROM Songs;
GO