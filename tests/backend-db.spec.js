// @ts-check
import { test, expect } from '@playwright/test';
import { execFileSync } from 'child_process';

const SQL_SERVER = process.env.UST_SQL_SERVER || '.\\SQLEXPRESS';
const SQL_DATABASE = process.env.UST_SQL_DATABASE || 'CourseModuleDB';

function runSqlQuery(query) {
    return execFileSync(
        'sqlcmd',
        ['-I', '-S', SQL_SERVER, '-d', SQL_DATABASE, '-E', '-h', '-1', '-W', '-s', '|', '-Q', `SET NOCOUNT ON; ${query}`],
        { encoding: 'utf8' }
    ).trim();
}

async function resolvePythonBeginner(request) {
    const domainsRes = await request.get('/api/domains');
    expect(domainsRes.status()).toBe(200);
    const { domains } = await domainsRes.json();
    const itDomain = domains.find((d) => d.domainName === 'IT');
    expect(itDomain).toBeTruthy();

    const coursesRes = await request.get(`/api/domains/${itDomain.domainId}/courses`);
    expect(coursesRes.status()).toBe(200);
    const { courses } = await coursesRes.json();
    const python = courses.find((c) => c.courseName === 'Python Programming');
    expect(python).toBeTruthy();

    const levelsRes = await request.get(`/api/courses/${python.courseId}/levels`);
    expect(levelsRes.status()).toBe(200);
    const { levels } = await levelsRes.json();
    const beginner = levels.find((l) => l.levelName === 'Beginner');
    expect(beginner).toBeTruthy();

    return { itDomain, python, beginner };
}

test.describe('Backend API & SQL Server Database Verification', () => {
    test('DB_001 - SQL Server CourseModuleDB tables and seeded data exist', async () => {
        const result = runSqlQuery(
            "SELECT " +
            "(SELECT COUNT(*) FROM dbo.Domains WHERE IsActive = 1), " +
            "(SELECT COUNT(*) FROM dbo.Courses WHERE IsActive = 1), " +
            "(SELECT COUNT(*) FROM dbo.CourseLevels WHERE IsActive = 1), " +
            "(SELECT COUNT(*) FROM dbo.Modules), " +
            "CASE WHEN OBJECT_ID(N'dbo.Enquiries', N'U') IS NOT NULL THEN 1 ELSE 0 END, " +
            "CASE WHEN OBJECT_ID(N'dbo.Enrollments', N'U') IS NOT NULL THEN 1 ELSE 0 END;"
        );

        const [domains, courses, levels, modules, hasEnquiries, hasEnrollments] = result.split('|').map(Number);

        expect(domains).toBeGreaterThan(0);
        expect(courses).toBeGreaterThan(0);
        expect(levels).toBeGreaterThan(0);
        expect(modules).toBeGreaterThan(0);
        expect(hasEnquiries).toBe(1);
        expect(hasEnrollments).toBe(1);
    });

    test('API_001 - GET /api/domains returns active SQL Server domains', async ({ request }) => {
        const dbDomainCount = Number(
            runSqlQuery('SELECT COUNT(DISTINCT d.DomainId) FROM dbo.Domains d INNER JOIN dbo.Courses c ON c.DomainId = d.DomainId WHERE d.IsActive = 1 AND c.IsActive = 1;')
        );

        const res = await request.get('/api/domains');
        expect(res.status()).toBe(200);

        const body = await res.json();
        expect(Array.isArray(body.domains)).toBe(true);
        expect(body.domains.length).toBe(dbDomainCount);

        const itDomain = body.domains.find((d) => d.domainName === 'IT');
        expect(itDomain).toBeTruthy();
        expect(itDomain.courseCount).toBeGreaterThan(0);
    });

    test('API_002 - Domain -> Courses -> Levels -> Course Level Details match SQL Server', async ({ request }) => {
        const domainsRes = await request.get('/api/domains');
        expect(domainsRes.status()).toBe(200);
        const { domains } = await domainsRes.json();
        const itDomain = domains.find((d) => d.domainName === 'IT');
        expect(itDomain).toBeTruthy();

        const coursesRes = await request.get(`/api/domains/${itDomain.domainId}/courses`);
        expect(coursesRes.status()).toBe(200);
        const coursesData = await coursesRes.json();
        expect(coursesData.courses.length).toBeGreaterThan(0);
        for (const c of coursesData.courses) {
            expect(c.domainId).toBe(itDomain.domainId);
        }

        const pythonCourse = coursesData.courses.find((c) => c.courseName === 'Python Programming');
        expect(pythonCourse).toBeTruthy();

        const levelsRes = await request.get(`/api/courses/${pythonCourse.courseId}/levels`);
        expect(levelsRes.status()).toBe(200);
        const levelsData = await levelsRes.json();
        expect(levelsData.levels.length).toBeGreaterThan(0);

        const beginner = levelsData.levels.find((l) => l.levelName === 'Beginner');
        expect(beginner).toBeTruthy();

        const detailRes = await request.get(`/api/courses/${pythonCourse.courseId}/levels/${beginner.courseLevelId}`);
        expect(detailRes.status()).toBe(200);
        const { courseDetail } = await detailRes.json();
        expect(courseDetail.courseName).toBe('Python Programming');
        expect(courseDetail.domainName).toBe('IT');
        expect(courseDetail.levelName).toBe('Beginner');
        expect(courseDetail.duration).toBeTruthy();
        expect(Array.isArray(courseDetail.modules)).toBe(true);
        expect(courseDetail.modules.length).toBeGreaterThan(0);
    });

    test('API_003 - Context-aware chat & interactive flow persists in Conversations tables', async ({ request }) => {
        let conversationId = null;
        try {
            const hiRes = await request.post('/api/chat', {
                data: { message: 'Hi' }
            });
            expect(hiRes.status()).toBe(200);
            const hiData = await hiRes.json();
            conversationId = hiData.conversationId;
            expect(conversationId).toBeTruthy();
            expect(hiData.buttons.some((b) => b.label === 'Available Domains')).toBe(true);

            const domRes = await request.post('/api/chat/interactive', {
                data: { conversationId, action: 'available_domains', label: 'Available Domains' }
            });
            expect(domRes.status()).toBe(200);
            const domData = await domRes.json();
            const itDomain = domData.domains.find((d) => d.domainName === 'IT');
            expect(itDomain).toBeTruthy();

            const crsRes = await request.post('/api/chat/interactive', {
                data: { conversationId, action: 'select_domain', domainId: itDomain.domainId, label: 'IT' }
            });
            expect(crsRes.status()).toBe(200);
            const crsData = await crsRes.json();
            const python = crsData.courses.find((c) => c.courseName === 'Python Programming');
            expect(python).toBeTruthy();

            const lvlRes = await request.post('/api/chat/interactive', {
                data: { conversationId, action: 'select_course', courseId: python.courseId, label: 'Python Programming' }
            });
            expect(lvlRes.status()).toBe(200);
            const lvlData = await lvlRes.json();
            const beginner = lvlData.levels.find((l) => l.levelName === 'Beginner');
            expect(beginner).toBeTruthy();

            const detRes = await request.post('/api/chat/interactive', {
                data: { conversationId, action: 'select_level', courseId: python.courseId, levelId: beginner.courseLevelId, label: 'Beginner' }
            });
            expect(detRes.status()).toBe(200);

            const durRes = await request.post('/api/chat', {
                data: { conversationId, message: 'What is the duration?' }
            });
            expect(durRes.status()).toBe(200);
            const durData = await durRes.json();
            expect(durData.replyText).toContain('2 Months');

            const unavailRes = await request.post('/api/chat', {
                data: { conversationId, message: 'Do you offer Blockchain?' }
            });
            expect(unavailRes.status()).toBe(200);
            const unavailData = await unavailRes.json();
            expect(unavailData.replyText.toLowerCase()).toContain('not currently available');

            const msgCount = Number(
                runSqlQuery(`SELECT COUNT(*) FROM dbo.ConversationMessages WHERE ConversationId = '${conversationId}';`)
            );
            expect(msgCount).toBeGreaterThanOrEqual(4);
        } finally {
            if (conversationId) {
                runSqlQuery(
                    `DELETE FROM dbo.ConversationMessages WHERE ConversationId = '${conversationId}'; ` +
                    `DELETE FROM dbo.Conversations WHERE ConversationId = '${conversationId}';`
                );
            }
        }
    });

    test('API_004 - POST /api/enquiries validates, persists to SQL Server, and blocks duplicates', async ({ request }) => {
        const testEmail = `pw.enq.${Date.now()}@example.com`;
        const submissionKey = `PW-ENQ-${Date.now()}`;

        try {
            const { itDomain, python } = await resolvePythonBeginner(request);

            const invalidRes = await request.post('/api/enquiries', {
                data: { name: '', email: 'bad-email', phone: '123', category: '', message: '' }
            });
            expect(invalidRes.status()).toBe(400);

            const payload = {
                name: 'Playwright Enquiry Test',
                email: testEmail,
                phone: '9876543210',
                category: 'Courses and Training',
                message: 'Testing enquiry persistence in SQL Server',
                domainId: itDomain.domainId,
                domainName: itDomain.domainName,
                courseId: python.courseId,
                courseName: python.courseName,
                submissionKey
            };

            const createRes = await request.post('/api/enquiries', { data: payload });
            expect(createRes.status()).toBe(201);
            const created = await createRes.json();
            expect(created.success).toBe(true);
            expect(created.enquiryId).toBeGreaterThan(0);

            const dupRes = await request.post('/api/enquiries', { data: payload });
            expect(dupRes.status()).toBe(200);
            const dup = await dupRes.json();
            expect(dup.duplicate).toBe(true);
            expect(dup.enquiryId).toBe(created.enquiryId);

            const dbRow = runSqlQuery(
                `SELECT EnquiryId, Name, CourseName FROM dbo.Enquiries WHERE EnquiryId = ${created.enquiryId};`
            );
            expect(dbRow).toContain(`${created.enquiryId}|Playwright Enquiry Test|Python Programming`);
        } finally {
            runSqlQuery(`DELETE FROM dbo.Enquiries WHERE Email = '${testEmail}';`);
        }
    });

    test('API_005 - POST /api/enrollments validates Role, persists to SQL Server, and blocks duplicates', async ({ request }) => {
        const testEmail = `pw.enroll.${Date.now()}@example.com`;
        const submissionKey = `PW-ENR-${Date.now()}`;

        try {
            const { itDomain, python, beginner } = await resolvePythonBeginner(request);

            const invalidRoleRes = await request.post('/api/enrollments', {
                data: {
                    courseId: python.courseId,
                    courseLevelId: beginner.courseLevelId,
                    fullName: 'Playwright Enroll Test',
                    email: testEmail,
                    mobile: '9876543210',
                    college: 'UST Institute',
                    role: 'Other',
                    customRole: '',
                    studyYear: 'Graduate / Working'
                }
            });
            expect(invalidRoleRes.status()).toBe(400);

            const payload = {
                domainId: itDomain.domainId,
                domainName: itDomain.domainName,
                courseId: python.courseId,
                courseName: python.courseName,
                courseLevelId: beginner.courseLevelId,
                levelName: beginner.levelName,
                duration: beginner.duration,
                fullName: 'Playwright Enroll Test',
                email: testEmail,
                mobile: '9876543210',
                college: 'UST Institute',
                role: 'Other',
                customRole: 'Software Developer',
                studyYear: 'Graduate / Working',
                submissionKey
            };

            const createRes = await request.post('/api/enrollments', { data: payload });
            expect(createRes.status()).toBe(201);
            const created = await createRes.json();
            expect(created.success).toBe(true);
            expect(created.enrollmentReference).toMatch(/^UST-\d{8}-[A-Z0-9]{6}$/);

            const dupRes = await request.post('/api/enrollments', { data: payload });
            expect(dupRes.status()).toBe(200);
            const dup = await dupRes.json();
            expect(dup.duplicate).toBe(true);
            expect(dup.enrollmentId).toBe(created.enrollmentId);

            const dbRow = runSqlQuery(
                `SELECT EnrollmentReference, FullName, UserRole, CustomRole, Status FROM dbo.Enrollments WHERE EnrollmentId = ${created.enrollmentId};`
            );
            expect(dbRow).toContain(`${created.enrollmentReference}|Playwright Enroll Test|Other|Software Developer|Submitted`);
        } finally {
            runSqlQuery(`DELETE FROM dbo.Enrollments WHERE Email = '${testEmail}';`);
        }
    });
});
