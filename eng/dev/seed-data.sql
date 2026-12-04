-- Seed data for DM Auth development environment
-- Test user and test client for development purposes
-- Each insert is guarded, so running this script again leaves an already seeded database unchanged.

-- Insert test user
-- Password: testpassword123 (BCrypt work factor 12)
IF NOT EXISTS (SELECT 1 FROM [Users] WHERE [Email] = 'test@example.com')
BEGIN
    INSERT INTO [Users] (
        [Id],
        [Email],
        [Username],
        [HashedPassword],
        [DisplayName],
        [IsActive],
        [EmailVerified],
        [CreatedAt]
    ) VALUES (
        NEWID(),
        'test@example.com',
        'testuser',
        '$2a$12$QvBFYYCsjgIyUCxRDBNoLuAfWbf7jrccRhZActh0I6hLL3Fpeu1Li',
        'Test User',
        1,
        1,
        SYSDATETIMEOFFSET()
    );
END;

-- Insert test client (public, no secret required)
IF NOT EXISTS (SELECT 1 FROM [Clients] WHERE [ClientId] = 'dmauth_test_client')
BEGIN
    INSERT INTO [Clients] (
        [Id],
        [ClientId],
        [ClientName],
        [ClientSecretHash],
        [ClientType],
        [OwnerId],
        [IsActive],
        [RedirectUris],
        [AllowedScopes],
        [CreatedAt]
    ) VALUES (
        NEWID(),
        'dmauth_test_client',
        'Test Client',
        NULL,
        'Public',
        (SELECT [Id] FROM [Users] WHERE [Email] = 'test@example.com'),
        1,
        '["http://localhost:5173"]',
        '["openid","profile","email","offline_access"]',
        SYSDATETIMEOFFSET()
    );
END;
