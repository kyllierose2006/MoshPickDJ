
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


INSERT INTO Songs (Id, Title, Artist, Album, FilePath, DurationSeconds)
VALUES 
(NEWID(), 'Barbie Girl', 'Aqua', 'Barbie Girl (Tiësto Remix)', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Barbie Girl.mp3', 197),
(NEWID(), 'Beat It', 'Michael Jackson', 'Thriller', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Beat It.mp3', 258),
(NEWID(), 'Billie Jean', 'Michael Jackson', 'Thriller', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Billie Jean.mp3', 293),
(NEWID(), 'Bohemian Rhapsody', 'Queen', 'Bohemian Rhapsody (The Original Soundtrack)', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Bohemian Rhapsody.mp3', 354),
(NEWID(), 'Bye Bye Bye', '*NSYNC', 'No Strings Attached', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Bye Bye Bye.mp3', 200),
(NEWID(), 'Careless Whisper', 'George Michael', 'Ladies & Gentlemen', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Careless Whisper.mp3', 300),
(NEWID(), 'Everybody (Backstreet''s Back) - Radio Edit', 'Backstreet Boys', 'Backstreet''s Back', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Everybody (Backstreet''s Back) - Radio Edit.mp3', 225),
(NEWID(), 'Hey Jude', 'The Beatles', 'Love', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Hey Jude.mp3', 238),
(NEWID(), 'Highway to Hell', 'AC/DC', 'Highway to Hell', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Highway to Hell.mp3', 208),
(NEWID(), 'I Will Always Love You', 'Whitney Houston', 'The Bodyguard - Original Soundtrack Album', 'C:\Users\My PC\source\repos\MoshPickDJ\music\I Will Always Love You.mp3', 271),
(NEWID(), 'In the End', 'Linkin Park', 'Hybrid Theory (Bonus Edition)', 'C:\Users\My PC\source\repos\MoshPickDJ\music\In the End.mp3', 216),
(NEWID(), 'It''s My Life', 'Bon Jovi', 'Crush', 'C:\Users\My PC\source\repos\MoshPickDJ\music\It''s My Life.mp3', 224),
(NEWID(), 'Kiss of Life', 'Sade', 'The Best of Sade', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Kiss of Life.mp3', 251),
(NEWID(), 'My Love', 'Westlife', 'Coast To Coast (Expanded Edition)', 'C:\Users\My PC\source\repos\MoshPickDJ\music\My Love.mp3', 231),
(NEWID(), 'My Way', 'Frank Sinatra', 'My Way (Expanded Edition)', 'C:\Users\My PC\source\repos\MoshPickDJ\music\My Way.mp3', 276),
(NEWID(), 'Never Gonna Give You Up', 'Rick Astley', 'Whenever You Need Somebody', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Never Gonna Give You Up.mp3', 213),
(NEWID(), 'Sweet Child O'' Mine', 'Guns N'' Roses', 'Appetite For Destruction', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Sweet Child O'' Mine.mp3', 356),
(NEWID(), 'Take on Me', 'a-ha', 'Hunting High and Low', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Take on Me.mp3', 225),
(NEWID(), 'Thriller', 'Michael Jackson', 'Thriller', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Thriller.mp3', 358),
(NEWID(), 'Yellow', 'Coldplay', 'Parachutes', 'C:\Users\My PC\source\repos\MoshPickDJ\music\Yellow.mp3', 266);
GO




DECLARE @q NVARCHAR(100) = '%Queen%';
SELECT * FROM Songs 
WHERE Title LIKE @q OR Artist LIKE @q;
GO

DROP TABLE Songs