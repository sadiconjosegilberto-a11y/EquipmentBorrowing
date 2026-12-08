BEGIN;

TRUNCATE TABLE "Borrowings", "Equipment", "Students" RESTART IDENTITY CASCADE;

INSERT INTO "Students" ("StudentNumber", "NormalizedStudentNumber", "Name", "ContactInfo", "IsAllowedToBorrow")
VALUES
    ('ST-100', 'ST-100', 'Ada Cruz', NULL, TRUE),
    ('ST-200', 'ST-200', 'Ben Diaz', NULL, FALSE),
    ('ST-300', 'ST-300', 'Cara Lim', NULL, TRUE),
    ('ST-400', 'ST-400', 'Dani Ong', NULL, TRUE);

INSERT INTO "Equipment" ("Identifier", "NormalizedIdentifier", "Name", "Description", "IsAvailable")
VALUES
    ('EQ-001', 'EQ-001', 'Camera',     NULL, FALSE),
    ('EQ-002', 'EQ-002', 'Laptop',     NULL, TRUE),
    ('EQ-003', 'EQ-003', 'Projector',  NULL, TRUE),
    ('EQ-004', 'EQ-004', 'Tablet',     NULL, FALSE),
    ('EQ-005', 'EQ-005', 'Microphone', NULL, FALSE),
    ('EQ-006', 'EQ-006', 'Tripod',     NULL, TRUE),
    ('EQ-007', 'EQ-007', 'Speaker',    NULL, TRUE);

INSERT INTO "Borrowings" ("StudentId", "EquipmentId", "DateBorrowed", "ExpectedReturnDate", "ReturnedDate", "Status")
VALUES
    (1, 1, CURRENT_DATE - 9, CURRENT_DATE - 1, NULL,             'Active'),
    (1, 3, CURRENT_DATE - 8, CURRENT_DATE + 2, CURRENT_DATE - 2, 'Returned'),
    (3, 4, CURRENT_DATE - 7, CURRENT_DATE + 2, NULL,             'Active'),
    (3, 5, CURRENT_DATE - 7, CURRENT_DATE + 2, NULL,             'Active');

COMMIT;
