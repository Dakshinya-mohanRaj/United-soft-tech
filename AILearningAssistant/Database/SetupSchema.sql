-- ============================================================================
-- United Soft Tech - AI Learning Assistant
-- SQL Server Schema Migration & Seed Script for CourseModuleDB (.\SQLEXPRESS)
-- Idempotent: safe to run multiple times without losing existing records.
-- ============================================================================

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

-- 1. Domains Table
IF OBJECT_ID(N'dbo.Domains', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Domains (
        DomainId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        DomainSlug NVARCHAR(100) NOT NULL,
        DomainName NVARCHAR(200) NOT NULL,
        Description NVARCHAR(500) NULL,
        DisplayOrder INT NOT NULL CONSTRAINT DF_Domains_DisplayOrder DEFAULT (0),
        IsActive BIT NOT NULL CONSTRAINT DF_Domains_IsActive DEFAULT (1),
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Domains_CreatedAt DEFAULT (SYSUTCDATETIME())
    );

    CREATE UNIQUE INDEX UX_Domains_DomainSlug ON dbo.Domains(DomainSlug);
END
GO

-- Seed canonical domains (only inserts if missing)
IF NOT EXISTS (SELECT 1 FROM dbo.Domains WHERE DomainSlug = N'it')
    INSERT INTO dbo.Domains (DomainSlug, DomainName, Description, DisplayOrder, IsActive)
    VALUES (N'it', N'IT', N'Software programming, web development, AI/ML, data analytics, and cybersecurity.', 1, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Domains WHERE DomainSlug = N'it-infrastructure')
    INSERT INTO dbo.Domains (DomainSlug, DomainName, Description, DisplayOrder, IsActive)
    VALUES (N'it-infrastructure', N'IT Infrastructure', N'Systems administration, hardware, networking, server management, and creative tools.', 2, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Domains WHERE DomainSlug = N'circuit')
    INSERT INTO dbo.Domains (DomainSlug, DomainName, Description, DisplayOrder, IsActive)
    VALUES (N'circuit', N'Circuit', N'Embedded systems, PCB design, VLSI, industrial automation, and MATLAB.', 3, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Domains WHERE DomainSlug = N'mechanical')
    INSERT INTO dbo.Domains (DomainSlug, DomainName, Description, DisplayOrder, IsActive)
    VALUES (N'mechanical', N'Mechanical', N'CAD/CAE modeling, structural/thermal simulation, and industrial product design.', 4, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Domains WHERE DomainSlug = N'civil')
    INSERT INTO dbo.Domains (DomainSlug, DomainName, Description, DisplayOrder, IsActive)
    VALUES (N'civil', N'Civil', N'BIM architecture, structural analysis, 3D rendering, and construction drafting.', 5, 1);
GO

-- Ensure any custom Domain string in Courses also has a corresponding Domains row
INSERT INTO dbo.Domains (DomainSlug, DomainName, DisplayOrder, IsActive)
SELECT DISTINCT
    LOWER(LTRIM(RTRIM(c.Domain))) AS DomainSlug,
    LTRIM(RTRIM(c.Domain)) AS DomainName,
    99 AS DisplayOrder,
    1 AS IsActive
FROM dbo.Courses c
WHERE c.Domain IS NOT NULL
  AND LTRIM(RTRIM(c.Domain)) <> N''
  AND NOT EXISTS (
      SELECT 1 FROM dbo.Domains d WHERE d.DomainSlug = LOWER(LTRIM(RTRIM(c.Domain)))
  );
GO

-- 2. Enhance dbo.Courses with DomainId & IsActive
IF COL_LENGTH(N'dbo.Courses', N'DomainId') IS NULL
BEGIN
    ALTER TABLE dbo.Courses ADD DomainId INT NULL;
END
GO

IF COL_LENGTH(N'dbo.Courses', N'IsActive') IS NULL
BEGIN
    ALTER TABLE dbo.Courses ADD IsActive BIT NOT NULL CONSTRAINT DF_Courses_IsActive DEFAULT (1);
END
GO

UPDATE c
SET c.DomainId = d.DomainId
FROM dbo.Courses c
INNER JOIN dbo.Domains d ON d.DomainSlug = LOWER(LTRIM(RTRIM(c.Domain)))
WHERE c.DomainId IS NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Courses_Domains')
BEGIN
    ALTER TABLE dbo.Courses
    ADD CONSTRAINT FK_Courses_Domains FOREIGN KEY (DomainId) REFERENCES dbo.Domains(DomainId);
END
GO

-- 3. CourseLevels Table
IF OBJECT_ID(N'dbo.CourseLevels', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CourseLevels (
        CourseLevelId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        CourseId INT NOT NULL,
        LevelName NVARCHAR(100) NOT NULL,
        DisplayLabel NVARCHAR(120) NOT NULL,
        LevelOrder INT NOT NULL CONSTRAINT DF_CourseLevels_LevelOrder DEFAULT (1),
        Duration NVARCHAR(100) NULL,
        Description NVARCHAR(MAX) NULL,
        Syllabus NVARCHAR(MAX) NULL,
        Prerequisites NVARCHAR(MAX) NULL,
        LearningOutcomes NVARCHAR(MAX) NULL,
        CourseUrl NVARCHAR(1000) NULL,
        Fee NVARCHAR(100) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_CourseLevels_IsActive DEFAULT (1),
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_CourseLevels_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT FK_CourseLevels_Courses FOREIGN KEY (CourseId) REFERENCES dbo.Courses(CourseId)
    );

    CREATE UNIQUE INDEX UX_CourseLevels_Course_Level ON dbo.CourseLevels(CourseId, LevelName);
END
GO

-- Optional CourseLevelId on Modules so level-specific modules can be added in SQL Server later
IF COL_LENGTH(N'dbo.Modules', N'CourseLevelId') IS NULL
BEGIN
    ALTER TABLE dbo.Modules ADD CourseLevelId INT NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Modules_CourseLevels')
BEGIN
    ALTER TABLE dbo.Modules
    ADD CONSTRAINT FK_Modules_CourseLevels FOREIGN KEY (CourseLevelId) REFERENCES dbo.CourseLevels(CourseLevelId);
END
GO

-- Seed verified CourseLevels from existing UST course data (matches Courses by CourseName)
;WITH SeedLevels (CourseName, LevelName, DisplayLabel, LevelOrder, Duration, Description, CourseUrl) AS (
    -- IT
    SELECT N'Cyber Security with Ethical Hacking', N'Beginner', N'Beginner', 1, N'2 Months',
        N'An introductory cybersecurity course that gives learners basic awareness of threats, safe computing, network fundamentals and an introduction to ethical hacking concepts.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=cyber-security-Beginner&category=it'
    UNION ALL SELECT N'Cyber Security with Ethical Hacking', N'Intermediate', N'Intermediate / Moderate', 2, N'3 Months',
        N'A hands-on intermediate ethical hacking course covering footprinting, scanning, phishing, network analysis and web server basics for real-world security testing.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=cyber-security-Intermediate&category=it'
    UNION ALL SELECT N'Cyber Security with Ethical Hacking', N'Advanced', N'Advanced', 3, N'4 Months',
        NULL, N'https://unitedsofttech.co.in/Courses'

    UNION ALL SELECT N'C++ Programming', N'Beginner', N'Beginner', 1, N'1 Month',
        N'Introductory C++ course covering program structure, basic syntax, primitive types, control flow, simple functions and standard strings to start building object-oriented skills.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=cpp-programming-beginner&category=it'
    UNION ALL SELECT N'C++ Programming', N'Intermediate', N'Intermediate / Moderate', 2, N'2 Months',
        N'A focused C++ intermediate course that teaches object-oriented programming, templates, the Standard Template Library and file & exception handling for robust applications.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=cpp-programming-Intermediate&category=it'
    UNION ALL SELECT N'C++ Programming', N'Advanced', N'Advanced', 3, N'3 Months',
        N'An industry-ready advanced C++ program covering modern C++ features, templates, concurrency, networking, tooling, and high-performance system design.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=cpp-programming-Advanced&category=it'

    UNION ALL SELECT N'Java Programming', N'Beginner', N'Beginner', 1, N'1 Month',
        N'Beginner Java course introducing syntax, basic object-oriented ideas, arrays, methods and simple console applications to start real-world Java development.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=java-Programming-Beginner&category=it'
    UNION ALL SELECT N'Java Programming', N'Intermediate', N'Intermediate / Moderate', 2, N'2 Months',
        N'Intermediate Java prepares learners to build modular, object-oriented applications using collections, file I/O, exceptions and basic data structures.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=Java%20Programming-Intermediate&category=it'
    UNION ALL SELECT N'Java Programming', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Comprehensive advanced Java program covering JVM internals, concurrency, streams, performance, testing and production practices for building scalable Java applications.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=Java%20Programming-Advanced&category=it'

    UNION ALL SELECT N'C Programming', N'Beginner', N'Beginner', 1, N'1 Month',
        N'A practical introduction to C covering program structure, data types, control flow, functions, arrays and basic input/output so learners can write working command-line programs.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=c-programming-Beginner&category=it'
    UNION ALL SELECT N'C Programming', N'Intermediate', N'Intermediate / Moderate', 2, N'1.5 Months',
        N'Intermediate C course focused on pointers, dynamic memory allocation, modular programming and core data-structure implementations to build more capable and efficient console applications.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=c-programming-Intermediate&category=it'
    UNION ALL SELECT N'C Programming', N'Advanced', N'Advanced', 3, N'2.5 Months',
        N'An advanced systems-level C course that covers memory optimization, toolchains, build automation, advanced debugging, and systems programming practices for production-quality C software.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=c-programming-Advanced&category=it'

    UNION ALL SELECT N'Python Programming', N'Beginner', N'Beginner', 1, N'2 Months',
        N'A beginner-friendly Python course teaching syntax, basic data types, lists, dictionaries and simple file operations to build small command-line applications.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=python-programming-Beginner&category=it'
    UNION ALL SELECT N'Python Programming', N'Intermediate', N'Intermediate / Moderate', 2, N'2 Months',
        N'Intermediate Python covers OOP, modules, generators, decorators, file & binary handling, and testing to build maintainable Python packages and utilities.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=Python%20Programming%20-%20Intermediate&category=it'
    UNION ALL SELECT N'Python Programming', N'Advanced', N'Advanced', 3, N'4 Months',
        N'An advanced, production-oriented Python program covering concurrency, data engineering basics, web & GUI, testing, packaging and deployment for real projects.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=python-programming-Advanced&category=it'

    UNION ALL SELECT N'PHP', N'Intermediate', N'Intermediate / Moderate', 2, N'2 Months',
        N'Intermediate PHP course focusing on core PHP programming, form handling, file management, sessions, and database connectivity.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=php-intermediate&category=it'
    UNION ALL SELECT N'PHP', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Advanced PHP course covering OOP, exception handling, advanced database operations, AJAX, and MVC concepts.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=php-advanced&category=it'

    UNION ALL SELECT N'Full Stack Web Development', N'Advanced', N'Advanced', 3, N'6 Months',
        N'Advanced full-stack web development program covering frontend, backend, databases, asynchronous JavaScript, Django frameworks, API integration and deployment.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=web-development-advanced&category=it'
    UNION ALL SELECT N'Android Application Development', N'Advanced', N'Advanced', 3, N'4 Months',
        N'Advanced Android development course covering application components, UI design, threading, data storage, device features and real-time applications.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=android-advanced&category=it'
    UNION ALL SELECT N'Diploma in Computer Application', N'Advanced', N'Advanced', 3, N'3 Months',
        N'An end-to-end DCA program that covers computer fundamentals, MS Office suite, internet productivity, digital safety and introductory programming to make students workplace-ready.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=Diploma%20in%20Computer%20Application%20-Advanced&category=it'
    UNION ALL SELECT N'Artificial Intelligence with Machine Learning', N'Advanced', N'Advanced', 3, N'6 Months',
        N'A focused advanced AI & ML program teaching classical AI algorithms, machine learning pipelines, deep learning, and deployment-ready systems.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=Artificial%20Intelligence%20with%20Machine%20Learning%20-%20Advanced&category=it'
    UNION ALL SELECT N'Power BI', N'Advanced', N'Advanced', 3, N'2.5 Months',
        N'A production-ready Power BI program covering ETL, data modelling, DAX, advanced visualization, Power BI service and real-world dashboard deployment.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=Power%20BI-Advanced&category=it'
    UNION ALL SELECT N'J2EE', N'Advanced', N'Advanced', 3, N'4 Months',
        N'Advanced J2EE course covering Servlets, JSP, JDBC, MVC architecture, EJB, Web Services and enterprise Java technologies.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=j2ee-advanced&category=it'
    UNION ALL SELECT N'DOTNET', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Advanced .NET course covering C#, Windows applications, ASP.NET web applications, ADO.NET, web services and enterprise development.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=dotnet-advanced&category=it'

    -- IT Infrastructure
    UNION ALL SELECT N'Adobe Photoshop', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Advanced Adobe Photoshop course focused on professional image editing, creative design, photo retouching, and real-world visual projects.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=adobe-photoshop&category=it-infrastructure'
    UNION ALL SELECT N'RHCE ' + NCHAR(8211) + N' Red Hat Certified Engineer', N'Advanced', N'Advanced', 3, N'4 Months',
        N'Advanced Linux system administration course based on Red Hat technologies, focusing on server management, security, automation, and enterprise deployment.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=rhce&category=it-infrastructure'
    UNION ALL SELECT N'NS-2 ' + NCHAR(8211) + N' Network Security', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Advanced network security course covering cyber threats, firewall technologies, secure communication, and enterprise security practices.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=ns2-network-security&category=it-infrastructure'
    UNION ALL SELECT N'MCSE ' + NCHAR(8211) + N' Microsoft Certified System Engineer', N'Advanced', N'Advanced', 3, N'4 Months',
        N'Advanced Windows Server administration course covering Active Directory, networking services, security, virtualization, and enterprise server management.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=mcse&category=it-infrastructure'
    UNION ALL SELECT N'Hardware & Networking', N'Advanced', N'Advanced', 3, N'4 Months',
        N'Comprehensive hardware and networking course covering computer assembly, operating systems, networking fundamentals, security, and real-world troubleshooting.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=hardware-networking&category=it-infrastructure'

    -- Circuit
    UNION ALL SELECT N'Embedded Systems', N'Beginner', N'Beginner', 1, N'3 Months',
        N'Embedded systems course covering microcontrollers, embedded C programming, and hardware interfacing.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=embedded-systems&category=circuit'
    UNION ALL SELECT N'Embedded Systems', N'Advanced', N'Advanced', 3, N'6 Months',
        N'Advanced embedded systems program focusing on embedded C, protocols, RTOS, and real-time Linux.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=advanced-embedded-systems&category=circuit'
    UNION ALL SELECT N'PCB Workshop ' + NCHAR(8211) + N' Real Time Techniques', N'Beginner', N'Beginner', 1, N'1 Month',
        N'Hands-on PCB workshop covering real-time PCB design, etching, schematic and layout techniques.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=pcb-workshop&category=circuit'
    UNION ALL SELECT N'PCB & Circuit Design', N'Intermediate', N'Intermediate / Moderate', 2, N'3 Months',
        N'Intermediate PCB and circuit design course focusing on circuit understanding, schematic design, basic PCB layout and simulation.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=pcb-circuit-design-intermediate&category=circuit'
    UNION ALL SELECT N'PCB & Circuit Design', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Professional PCB and circuit design course covering schematic creation, PCB layout, simulation, and industry tools.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=pcb-circuit-design&category=circuit'
    UNION ALL SELECT N'PLC & SCADA', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Industrial automation course covering PLC programming, SCADA systems, and real-time control.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=plc-scada&category=circuit'
    UNION ALL SELECT N'LabVIEW', N'Advanced', N'Advanced', 3, N'3 Months',
        N'LabVIEW programming course focusing on graphical programming, DAQ systems, and hardware interfacing.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=labview&category=circuit'
    UNION ALL SELECT N'VLSI Design', N'Advanced', N'Advanced', 3, N'3 Months',
        N'VLSI design course covering MOS devices, digital systems, and logic design.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=vlsi-design&category=circuit'
    UNION ALL SELECT N'MATLAB', N'Advanced', N'Advanced', 3, N'4 Months',
        N'Comprehensive MATLAB course covering programming, simulation, signal processing, image processing and Simulink.',
        NULL

    -- Mechanical
    UNION ALL SELECT N'ANSYS', N'Beginner', N'Beginner', 1, N'2 Months',
        N'Beginner-level ANSYS course covering fundamentals of structural, thermal and CFD analysis using APDL and Workbench.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=ansys-basics&category=mechanical'
    UNION ALL SELECT N'ANSYS', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Advanced ANSYS course covering structural, thermal, CFD, dynamic analysis and Workbench with real-world engineering applications.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=ansys-advanced&category=mechanical'
    UNION ALL SELECT N'SOLIDWORKS', N'Beginner', N'Beginner', 1, N'2 Months',
        N'Beginner SOLIDWORKS course covering sketching, basic part modeling, assemblies, sheet metal and drafting.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=solidworks-basic&category=mechanical'
    UNION ALL SELECT N'SOLIDWORKS', N'Intermediate', N'Intermediate / Moderate', 2, N'3 Months',
        N'Intermediate SOLIDWORKS course covering solid modeling, assemblies, surface modeling, sheet metal, drafting and basic simulation.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=solidworks-intermediate&category=mechanical'
    UNION ALL SELECT N'SOLIDWORKS', N'Advanced', N'Advanced', 3, N'4 Months',
        N'Advanced SOLIDWORKS course covering complex part modeling, surface modeling, assemblies, simulation and CAM basics.',
        NULL
    UNION ALL SELECT N'CATIA', N'Advanced', N'Advanced', 3, N'4 Months',
        N'Advanced CATIA course covering complex part modeling, assemblies, surface design, sheet metal and industrial applications.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=catia-advanced&category=mechanical'
    UNION ALL SELECT N'CREO Parametric', N'Advanced', N'Advanced', 3, N'4 Months',
        N'Advanced CREO Parametric course covering complex part modeling, surface design, sheet metal, assemblies, mechanisms and drafting.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=creo-parametric-advanced&category=mechanical'
    UNION ALL SELECT N'NX CAD', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Advanced NX CAD course covering parametric modeling, synchronous modeling, surface design, sheet metal, assemblies and drafting.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=nx-cad-advanced&category=mechanical'

    -- Civil
    UNION ALL SELECT N'SketchUp ' + NCHAR(8211) + N' 3D Modeling & Rendering', N'Advanced', N'Advanced', 3, N'2 Months',
        N'Professional SketchUp course covering 3D modeling, interior and architectural design, layouts, rendering, and V-Ray workflow.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=sketchup-design&category=civil'
    UNION ALL SELECT N'STAAD.Pro', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Professional STAAD.Pro course covering structural analysis and design of beams, trusses, buildings, tanks, and advanced load conditions.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=staad-pro&category=civil'
    UNION ALL SELECT N'Revit Architecture', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Professional Revit Architecture course covering BIM concepts, architectural modeling, documentation, massing, and site design.',
        N'https://unitedsofttech.co.in/CourseDetails.aspx?id=revit-architecture&category=civil'
    UNION ALL SELECT N'AutoCAD Civil', N'Advanced', N'Advanced', 3, N'3 Months',
        N'Professional AutoCAD Civil course covering 2D drafting, 3D modeling, layout preparation, rendering, and construction drawings.',
        NULL
)
INSERT INTO dbo.CourseLevels (CourseId, LevelName, DisplayLabel, LevelOrder, Duration, Description, CourseUrl, IsActive)
SELECT
    c.CourseId,
    s.LevelName,
    s.DisplayLabel,
    s.LevelOrder,
    COALESCE(s.Duration, c.Duration),
    COALESCE(s.Description, c.Description),
    COALESCE(s.CourseUrl, c.SourceUrl),
    1
FROM SeedLevels s
INNER JOIN dbo.Courses c ON c.CourseName = s.CourseName
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.CourseLevels cl
    WHERE cl.CourseId = c.CourseId AND cl.LevelName = s.LevelName
);
GO

-- 4. Enhance dbo.Conversations for full context awareness
IF COL_LENGTH(N'dbo.Conversations', N'SelectedDomainId') IS NULL
    ALTER TABLE dbo.Conversations ADD SelectedDomainId INT NULL;
IF COL_LENGTH(N'dbo.Conversations', N'SelectedLevelId') IS NULL
    ALTER TABLE dbo.Conversations ADD SelectedLevelId INT NULL;
IF COL_LENGTH(N'dbo.Conversations', N'LastUserMessage') IS NULL
    ALTER TABLE dbo.Conversations ADD LastUserMessage NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.Conversations', N'LastAssistantMessage') IS NULL
    ALTER TABLE dbo.Conversations ADD LastAssistantMessage NVARCHAR(MAX) NULL;
GO

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

-- 5. Enquiries Table
IF OBJECT_ID(N'dbo.Enquiries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Enquiries (
        EnquiryId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ConversationId UNIQUEIDENTIFIER NULL,
        Name NVARCHAR(200) NOT NULL,
        Email NVARCHAR(256) NOT NULL,
        Phone NVARCHAR(30) NOT NULL,
        Category NVARCHAR(150) NOT NULL,
        Message NVARCHAR(MAX) NOT NULL,
        DomainId INT NULL,
        DomainName NVARCHAR(200) NULL,
        CourseId INT NULL,
        CourseName NVARCHAR(300) NULL,
        CourseLevelId INT NULL,
        LevelName NVARCHAR(100) NULL,
        SubmissionKey NVARCHAR(128) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Enquiries_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Enquiries_SubmissionKey' AND object_id = OBJECT_ID(N'dbo.Enquiries'))
BEGIN
    CREATE UNIQUE INDEX UX_Enquiries_SubmissionKey
        ON dbo.Enquiries(SubmissionKey)
        WHERE SubmissionKey IS NOT NULL;
END
GO

-- 6. Enrollments Table
IF OBJECT_ID(N'dbo.Enrollments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Enrollments (
        EnrollmentId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        EnrollmentReference NVARCHAR(64) NOT NULL,
        ConversationId UNIQUEIDENTIFIER NULL,
        DomainId INT NULL,
        DomainName NVARCHAR(200) NOT NULL,
        CourseId INT NOT NULL,
        CourseName NVARCHAR(300) NOT NULL,
        CourseLevelId INT NULL,
        LevelName NVARCHAR(100) NOT NULL,
        Duration NVARCHAR(100) NULL,
        CourseFee NVARCHAR(100) NULL,
        FullName NVARCHAR(200) NOT NULL,
        Email NVARCHAR(256) NOT NULL,
        Mobile NVARCHAR(30) NOT NULL,
        College NVARCHAR(300) NOT NULL,
        Department NVARCHAR(200) NULL,
        UserRole NVARCHAR(100) NULL,
        CustomRole NVARCHAR(200) NULL,
        StudyYear NVARCHAR(100) NOT NULL,
        StudentId NVARCHAR(100) NULL,
        AdditionalMessage NVARCHAR(MAX) NULL,
        PaymentMethod NVARCHAR(100) NULL,
        Status NVARCHAR(50) NOT NULL CONSTRAINT DF_Enrollments_Status DEFAULT (N'Submitted'),
        SubmissionKey NVARCHAR(128) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Enrollments_CreatedAt DEFAULT (SYSUTCDATETIME())
    );
END
GO

-- Safe migration for existing Enrollments tables without deleting existing records
IF COL_LENGTH(N'dbo.Enrollments', N'UserRole') IS NULL
BEGIN
    ALTER TABLE dbo.Enrollments ADD UserRole NVARCHAR(100) NULL;
END
GO

IF COL_LENGTH(N'dbo.Enrollments', N'CustomRole') IS NULL
BEGIN
    ALTER TABLE dbo.Enrollments ADD CustomRole NVARCHAR(200) NULL;
END
GO

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Enrollments')
      AND name = N'Department'
      AND is_nullable = 0
)
BEGIN
    ALTER TABLE dbo.Enrollments ALTER COLUMN Department NVARCHAR(200) NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Enrollments_Reference' AND object_id = OBJECT_ID(N'dbo.Enrollments'))
BEGIN
    CREATE UNIQUE INDEX UX_Enrollments_Reference ON dbo.Enrollments(EnrollmentReference);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Enrollments_SubmissionKey' AND object_id = OBJECT_ID(N'dbo.Enrollments'))
BEGIN
    CREATE UNIQUE INDEX UX_Enrollments_SubmissionKey
        ON dbo.Enrollments(SubmissionKey)
        WHERE SubmissionKey IS NOT NULL;
END
GO
