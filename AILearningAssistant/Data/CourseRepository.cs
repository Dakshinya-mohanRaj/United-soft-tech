using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using AILearningAssistant.Models;

namespace AILearningAssistant.Data
{
    public class CourseRepository
    {
        private readonly string _connectionString;

        public CourseRepository()
        {
            var setting = ConfigurationManager.ConnectionStrings["CourseModuleDb"];
            if (setting == null || string.IsNullOrWhiteSpace(setting.ConnectionString))
            {
                throw new InvalidOperationException("Connection string 'CourseModuleDb' is not configured in Web.config.");
            }
            _connectionString = setting.ConnectionString;
        }

        private SqlConnection CreateOpenConnection()
        {
            var conn = new SqlConnection(_connectionString);
            conn.Open();
            return conn;
        }

        /// <summary>
        /// Ensures any newly inserted Courses rows with a string Domain (and NULL DomainId)
        /// are automatically mapped into dbo.Domains so new SQL Server domains appear dynamically.
        /// </summary>
        private void SyncUnmappedCourseDomains(SqlConnection conn)
        {
            const string sql = @"
INSERT INTO dbo.Domains (DomainSlug, DomainName, DisplayOrder, IsActive)
SELECT DISTINCT
    LOWER(LTRIM(RTRIM(c.Domain))),
    LTRIM(RTRIM(c.Domain)),
    99,
    1
FROM dbo.Courses c
WHERE c.Domain IS NOT NULL
  AND LTRIM(RTRIM(c.Domain)) <> N''
  AND c.DomainId IS NULL
  AND NOT EXISTS (
      SELECT 1 FROM dbo.Domains d
      WHERE d.DomainSlug = LOWER(LTRIM(RTRIM(c.Domain)))
         OR LOWER(d.DomainName) = LOWER(LTRIM(RTRIM(c.Domain)))
  );

UPDATE c
SET c.DomainId = d.DomainId
FROM dbo.Courses c
INNER JOIN dbo.Domains d
    ON d.DomainSlug = LOWER(LTRIM(RTRIM(c.Domain)))
    OR LOWER(d.DomainName) = LOWER(LTRIM(RTRIM(c.Domain)))
WHERE c.DomainId IS NULL
  AND c.Domain IS NOT NULL
  AND LTRIM(RTRIM(c.Domain)) <> N'';";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.ExecuteNonQuery();
            }
        }

        public List<DomainDto> GetAvailableDomains()
        {
            var result = new List<DomainDto>();
            using (var conn = CreateOpenConnection())
            {
                SyncUnmappedCourseDomains(conn);

                const string sql = @"
SELECT
    d.DomainId,
    d.DomainSlug,
    d.DomainName,
    d.Description,
    COUNT(c.CourseId) AS CourseCount
FROM dbo.Domains d
INNER JOIN dbo.Courses c ON c.DomainId = d.DomainId AND c.IsActive = 1
WHERE d.IsActive = 1
GROUP BY d.DomainId, d.DomainSlug, d.DomainName, d.Description, d.DisplayOrder
HAVING COUNT(c.CourseId) > 0
ORDER BY d.DisplayOrder, d.DomainName;";

                using (var cmd = new SqlCommand(sql, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(new DomainDto
                        {
                            DomainId = reader.GetInt32(0),
                            DomainSlug = reader.GetString(1),
                            DomainName = reader.GetString(2),
                            Description = reader.IsDBNull(3) ? null : reader.GetString(3),
                            CourseCount = reader.GetInt32(4)
                        });
                    }
                }
            }
            return result;
        }

        public DomainDto GetDomainById(int domainId)
        {
            using (var conn = CreateOpenConnection())
            {
                SyncUnmappedCourseDomains(conn);

                const string sql = @"
SELECT
    d.DomainId,
    d.DomainSlug,
    d.DomainName,
    d.Description,
    (SELECT COUNT(*) FROM dbo.Courses c WHERE c.DomainId = d.DomainId AND c.IsActive = 1) AS CourseCount
FROM dbo.Domains d
WHERE d.DomainId = @DomainId AND d.IsActive = 1;";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@DomainId", domainId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        return new DomainDto
                        {
                            DomainId = reader.GetInt32(0),
                            DomainSlug = reader.GetString(1),
                            DomainName = reader.GetString(2),
                            Description = reader.IsDBNull(3) ? null : reader.GetString(3),
                            CourseCount = reader.GetInt32(4)
                        };
                    }
                }
            }
        }

        public List<CourseDto> GetCoursesByDomain(int domainId)
        {
            var courses = new List<CourseDto>();
            var byId = new Dictionary<int, CourseDto>();

            using (var conn = CreateOpenConnection())
            {
                SyncUnmappedCourseDomains(conn);

                const string sql = @"
SELECT
    c.CourseId,
    d.DomainId,
    d.DomainName,
    d.DomainSlug,
    c.CourseName,
    c.Description,
    c.Duration,
    c.SourceUrl
FROM dbo.Courses c
INNER JOIN dbo.Domains d ON d.DomainId = c.DomainId
WHERE c.DomainId = @DomainId
  AND c.IsActive = 1
  AND d.IsActive = 1
ORDER BY c.CourseName;";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@DomainId", domainId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var dto = new CourseDto
                            {
                                CourseId = reader.GetInt32(0),
                                DomainId = reader.GetInt32(1),
                                DomainName = reader.GetString(2),
                                DomainSlug = reader.GetString(3),
                                CourseName = reader.GetString(4),
                                Description = reader.IsDBNull(5) ? null : reader.GetString(5),
                                Duration = reader.IsDBNull(6) ? null : reader.GetString(6),
                                SourceUrl = reader.IsDBNull(7) ? null : reader.GetString(7)
                            };
                            courses.Add(dto);
                            byId[dto.CourseId] = dto;
                        }
                    }
                }

                if (courses.Count > 0)
                {
                    const string levelsSql = @"
SELECT
    cl.CourseLevelId,
    cl.CourseId,
    cl.LevelName,
    cl.DisplayLabel,
    cl.LevelOrder,
    cl.Duration,
    cl.Description,
    cl.Syllabus,
    cl.Prerequisites,
    cl.LearningOutcomes,
    cl.CourseUrl,
    cl.Fee
FROM dbo.CourseLevels cl
INNER JOIN dbo.Courses c ON c.CourseId = cl.CourseId
WHERE c.DomainId = @DomainId AND c.IsActive = 1 AND cl.IsActive = 1
ORDER BY cl.LevelOrder, cl.CourseLevelId;";

                    using (var cmd = new SqlCommand(levelsSql, conn))
                    {
                        cmd.Parameters.AddWithValue("@DomainId", domainId);
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                int cid = reader.GetInt32(1);
                                if (byId.TryGetValue(cid, out var parent))
                                {
                                    parent.SupportedLevels.Add(ReadCourseLevel(reader));
                                }
                            }
                        }
                    }
                }
            }

            return courses;
        }

        public List<CourseDto> GetAllActiveCourses()
        {
            var courses = new List<CourseDto>();
            var byId = new Dictionary<int, CourseDto>();

            using (var conn = CreateOpenConnection())
            {
                SyncUnmappedCourseDomains(conn);

                const string sql = @"
SELECT
    c.CourseId,
    d.DomainId,
    d.DomainName,
    d.DomainSlug,
    c.CourseName,
    c.Description,
    c.Duration,
    c.SourceUrl
FROM dbo.Courses c
INNER JOIN dbo.Domains d ON d.DomainId = c.DomainId
WHERE c.IsActive = 1 AND d.IsActive = 1
ORDER BY d.DisplayOrder, c.CourseName;";

                using (var cmd = new SqlCommand(sql, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var dto = new CourseDto
                        {
                            CourseId = reader.GetInt32(0),
                            DomainId = reader.GetInt32(1),
                            DomainName = reader.GetString(2),
                            DomainSlug = reader.GetString(3),
                            CourseName = reader.GetString(4),
                            Description = reader.IsDBNull(5) ? null : reader.GetString(5),
                            Duration = reader.IsDBNull(6) ? null : reader.GetString(6),
                            SourceUrl = reader.IsDBNull(7) ? null : reader.GetString(7)
                        };
                        courses.Add(dto);
                        byId[dto.CourseId] = dto;
                    }
                }

                const string levelsSql = @"
SELECT
    cl.CourseLevelId,
    cl.CourseId,
    cl.LevelName,
    cl.DisplayLabel,
    cl.LevelOrder,
    cl.Duration,
    cl.Description,
    cl.Syllabus,
    cl.Prerequisites,
    cl.LearningOutcomes,
    cl.CourseUrl,
    cl.Fee
FROM dbo.CourseLevels cl
INNER JOIN dbo.Courses c ON c.CourseId = cl.CourseId
WHERE c.IsActive = 1 AND cl.IsActive = 1
ORDER BY cl.CourseId, cl.LevelOrder;";

                using (var cmd = new SqlCommand(levelsSql, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        int cid = reader.GetInt32(1);
                        if (byId.TryGetValue(cid, out var parent))
                        {
                            parent.SupportedLevels.Add(ReadCourseLevel(reader));
                        }
                    }
                }
            }

            return courses;
        }

        public CourseDetailDto GetCourseById(int courseId)
        {
            using (var conn = CreateOpenConnection())
            {
                SyncUnmappedCourseDomains(conn);

                const string sql = @"
SELECT
    c.CourseId,
    d.DomainId,
    d.DomainName,
    c.CourseName,
    c.Duration,
    c.Description,
    c.SourceUrl
FROM dbo.Courses c
INNER JOIN dbo.Domains d ON d.DomainId = c.DomainId
WHERE c.CourseId = @CourseId AND c.IsActive = 1 AND d.IsActive = 1;";

                CourseDetailDto detail = null;
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@CourseId", courseId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        detail = new CourseDetailDto
                        {
                            CourseId = reader.GetInt32(0),
                            DomainId = reader.GetInt32(1),
                            DomainName = reader.GetString(2),
                            CourseName = reader.GetString(3),
                            Duration = reader.IsDBNull(4) ? null : reader.GetString(4),
                            Description = reader.IsDBNull(5) ? null : reader.GetString(5),
                            CourseUrl = reader.IsDBNull(6) ? null : reader.GetString(6)
                        };
                    }
                }

                detail.SupportedLevels = GetCourseLevelsInternal(conn, courseId);
                detail.Modules = GetModulesInternal(conn, courseId, null);
                return detail;
            }
        }

        public List<CourseLevelDto> GetCourseLevels(int courseId)
        {
            using (var conn = CreateOpenConnection())
            {
                return GetCourseLevelsInternal(conn, courseId);
            }
        }

        public CourseDetailDto GetCourseLevelDetails(int courseId, int levelId)
        {
            using (var conn = CreateOpenConnection())
            {
                SyncUnmappedCourseDomains(conn);

                const string sql = @"
SELECT
    c.CourseId,
    d.DomainId,
    d.DomainName,
    c.CourseName,
    cl.CourseLevelId,
    cl.LevelName,
    cl.DisplayLabel,
    COALESCE(NULLIF(LTRIM(RTRIM(cl.Duration)), N''), c.Duration) AS Duration,
    COALESCE(NULLIF(LTRIM(RTRIM(cl.Description)), N''), c.Description) AS Description,
    cl.Syllabus,
    cl.Prerequisites,
    cl.LearningOutcomes,
    COALESCE(NULLIF(LTRIM(RTRIM(cl.CourseUrl)), N''), c.SourceUrl) AS CourseUrl,
    cl.Fee
FROM dbo.CourseLevels cl
INNER JOIN dbo.Courses c ON c.CourseId = cl.CourseId
INNER JOIN dbo.Domains d ON d.DomainId = c.DomainId
WHERE cl.CourseId = @CourseId
  AND cl.CourseLevelId = @CourseLevelId
  AND cl.IsActive = 1
  AND c.IsActive = 1
  AND d.IsActive = 1;";

                CourseDetailDto detail = null;
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@CourseId", courseId);
                    cmd.Parameters.AddWithValue("@CourseLevelId", levelId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        detail = new CourseDetailDto
                        {
                            CourseId = reader.GetInt32(0),
                            DomainId = reader.GetInt32(1),
                            DomainName = reader.GetString(2),
                            CourseName = reader.GetString(3),
                            CourseLevelId = reader.GetInt32(4),
                            LevelName = reader.GetString(5),
                            LevelDisplayLabel = reader.GetString(6),
                            Duration = reader.IsDBNull(7) ? null : reader.GetString(7),
                            Description = reader.IsDBNull(8) ? null : reader.GetString(8),
                            Syllabus = reader.IsDBNull(9) ? null : reader.GetString(9),
                            Prerequisites = reader.IsDBNull(10) ? null : reader.GetString(10),
                            LearningOutcomes = reader.IsDBNull(11) ? null : reader.GetString(11),
                            CourseUrl = reader.IsDBNull(12) ? null : reader.GetString(12),
                            Fee = reader.IsDBNull(13) ? null : reader.GetString(13)
                        };
                    }
                }

                detail.SupportedLevels = GetCourseLevelsInternal(conn, courseId);
                detail.Modules = GetModulesInternal(conn, courseId, levelId);
                return detail;
            }
        }

        private List<CourseLevelDto> GetCourseLevelsInternal(SqlConnection conn, int courseId)
        {
            var list = new List<CourseLevelDto>();
            const string sql = @"
SELECT
    cl.CourseLevelId,
    cl.CourseId,
    cl.LevelName,
    cl.DisplayLabel,
    cl.LevelOrder,
    cl.Duration,
    cl.Description,
    cl.Syllabus,
    cl.Prerequisites,
    cl.LearningOutcomes,
    cl.CourseUrl,
    cl.Fee
FROM dbo.CourseLevels cl
INNER JOIN dbo.Courses c ON c.CourseId = cl.CourseId
WHERE cl.CourseId = @CourseId
  AND cl.IsActive = 1
  AND c.IsActive = 1
ORDER BY cl.LevelOrder, cl.CourseLevelId;";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@CourseId", courseId);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(ReadCourseLevel(reader));
                    }
                }
            }
            return list;
        }

        private List<ModuleDto> GetModulesInternal(SqlConnection conn, int courseId, int? levelId)
        {
            var list = new List<ModuleDto>();

            if (levelId.HasValue)
            {
                const string levelSpecificSql = @"
SELECT ModuleId, CourseId, CourseLevelId, ModuleOrder, ModuleName, ModuleDescription
FROM dbo.Modules
WHERE CourseId = @CourseId AND CourseLevelId = @CourseLevelId
ORDER BY ModuleOrder, ModuleId;";

                using (var cmd = new SqlCommand(levelSpecificSql, conn))
                {
                    cmd.Parameters.AddWithValue("@CourseId", courseId);
                    cmd.Parameters.AddWithValue("@CourseLevelId", levelId.Value);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(ReadModule(reader));
                        }
                    }
                }

                if (list.Count > 0)
                {
                    return list;
                }
            }

            const string courseSql = @"
SELECT ModuleId, CourseId, CourseLevelId, ModuleOrder, ModuleName, ModuleDescription
FROM dbo.Modules
WHERE CourseId = @CourseId AND CourseLevelId IS NULL
ORDER BY ModuleOrder, ModuleId;";

            using (var cmd = new SqlCommand(courseSql, conn))
            {
                cmd.Parameters.AddWithValue("@CourseId", courseId);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(ReadModule(reader));
                    }
                }
            }

            return list;
        }

        private static CourseLevelDto ReadCourseLevel(SqlDataReader reader)
        {
            return new CourseLevelDto
            {
                CourseLevelId = reader.GetInt32(0),
                CourseId = reader.GetInt32(1),
                LevelName = reader.GetString(2),
                DisplayLabel = reader.GetString(3),
                LevelOrder = reader.GetInt32(4),
                Duration = reader.IsDBNull(5) ? null : reader.GetString(5),
                Description = reader.IsDBNull(6) ? null : reader.GetString(6),
                Syllabus = reader.IsDBNull(7) ? null : reader.GetString(7),
                Prerequisites = reader.IsDBNull(8) ? null : reader.GetString(8),
                LearningOutcomes = reader.IsDBNull(9) ? null : reader.GetString(9),
                CourseUrl = reader.IsDBNull(10) ? null : reader.GetString(10),
                Fee = reader.IsDBNull(11) ? null : reader.GetString(11)
            };
        }

        private static ModuleDto ReadModule(SqlDataReader reader)
        {
            return new ModuleDto
            {
                ModuleId = reader.GetInt32(0),
                CourseId = reader.GetInt32(1),
                CourseLevelId = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2),
                ModuleOrder = reader.GetInt32(3),
                ModuleName = reader.GetString(4),
                ModuleDescription = reader.IsDBNull(5) ? null : reader.GetString(5)
            };
        }

        public ConversationContextDto GetOrCreateConversation(Guid? conversationId)
        {
            using (var conn = CreateOpenConnection())
            {
                if (conversationId.HasValue && conversationId.Value != Guid.Empty)
                {
                    const string selectSql = @"
SELECT
    conv.ConversationId,
    conv.SelectedDomainId,
    d.DomainName,
    conv.SelectedCourseId,
    c.CourseName,
    conv.SelectedLevelId,
    cl.LevelName,
    conv.CurrentStep,
    conv.LastUserMessage,
    conv.LastAssistantMessage
FROM dbo.Conversations conv
LEFT JOIN dbo.Domains d ON d.DomainId = conv.SelectedDomainId
LEFT JOIN dbo.Courses c ON c.CourseId = conv.SelectedCourseId
LEFT JOIN dbo.CourseLevels cl ON cl.CourseLevelId = conv.SelectedLevelId
WHERE conv.ConversationId = @ConversationId;";

                    using (var cmd = new SqlCommand(selectSql, conn))
                    {
                        cmd.Parameters.AddWithValue("@ConversationId", conversationId.Value);
                        using (var reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                return new ConversationContextDto
                                {
                                    ConversationId = reader.GetGuid(0),
                                    SelectedDomainId = reader.IsDBNull(1) ? (int?)null : reader.GetInt32(1),
                                    SelectedDomainName = reader.IsDBNull(2) ? null : reader.GetString(2),
                                    SelectedCourseId = reader.IsDBNull(3) ? (int?)null : reader.GetInt32(3),
                                    SelectedCourseName = reader.IsDBNull(4) ? null : reader.GetString(4),
                                    SelectedLevelId = reader.IsDBNull(5) ? (int?)null : reader.GetInt32(5),
                                    SelectedLevelName = reader.IsDBNull(6) ? null : reader.GetString(6),
                                    CurrentStep = reader.IsDBNull(7) ? "welcome" : reader.GetString(7),
                                    LastUserMessage = reader.IsDBNull(8) ? null : reader.GetString(8),
                                    LastAssistantMessage = reader.IsDBNull(9) ? null : reader.GetString(9)
                                };
                            }
                        }
                    }
                }

                var newId = (conversationId.HasValue && conversationId.Value != Guid.Empty)
                    ? conversationId.Value
                    : Guid.NewGuid();

                const string insertSql = @"
INSERT INTO dbo.Conversations (ConversationId, CurrentStep, CreatedAt, UpdatedAt)
VALUES (@ConversationId, N'welcome', SYSUTCDATETIME(), SYSUTCDATETIME());";

                using (var cmd = new SqlCommand(insertSql, conn))
                {
                    cmd.Parameters.AddWithValue("@ConversationId", newId);
                    cmd.ExecuteNonQuery();
                }

                return new ConversationContextDto
                {
                    ConversationId = newId,
                    CurrentStep = "welcome"
                };
            }
        }

        public void SaveConversationTurn(
            ConversationContextDto context,
            string userMessage,
            string selectedOption,
            string assistantMessage)
        {
            using (var conn = CreateOpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    const string updateSql = @"
UPDATE dbo.Conversations
SET
    Interest = @Interest,
    ExperienceLevel = @ExperienceLevel,
    SelectedDomainId = @SelectedDomainId,
    SelectedCourseId = @SelectedCourseId,
    SelectedLevelId = @SelectedLevelId,
    CurrentStep = @CurrentStep,
    LastUserMessage = @LastUserMessage,
    LastAssistantMessage = @LastAssistantMessage,
    UpdatedAt = SYSUTCDATETIME()
WHERE ConversationId = @ConversationId;";

                    using (var cmd = new SqlCommand(updateSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@ConversationId", context.ConversationId);
                        cmd.Parameters.AddWithValue("@Interest", (object)context.SelectedDomainName ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@ExperienceLevel", (object)context.SelectedLevelName ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@SelectedDomainId", (object)context.SelectedDomainId ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@SelectedCourseId", (object)context.SelectedCourseId ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@SelectedLevelId", (object)context.SelectedLevelId ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@CurrentStep", string.IsNullOrWhiteSpace(context.CurrentStep) ? "active" : context.CurrentStep);
                        cmd.Parameters.AddWithValue("@LastUserMessage", (object)userMessage ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@LastAssistantMessage", (object)assistantMessage ?? DBNull.Value);
                        cmd.ExecuteNonQuery();
                    }

                    if (!string.IsNullOrWhiteSpace(userMessage))
                    {
                        InsertConversationMessage(conn, tx, context.ConversationId, "user", userMessage, selectedOption);
                    }

                    if (!string.IsNullOrWhiteSpace(assistantMessage))
                    {
                        InsertConversationMessage(conn, tx, context.ConversationId, "assistant", assistantMessage, null);
                    }

                    tx.Commit();
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        private static void InsertConversationMessage(
            SqlConnection conn,
            SqlTransaction tx,
            Guid conversationId,
            string role,
            string content,
            string selectedOption)
        {
            const string sql = @"
INSERT INTO dbo.ConversationMessages (ConversationId, Role, Content, SelectedOption, CreatedAt)
VALUES (@ConversationId, @Role, @Content, @SelectedOption, SYSUTCDATETIME());";

            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@ConversationId", conversationId);
                cmd.Parameters.AddWithValue("@Role", role);
                cmd.Parameters.AddWithValue("@Content", content);
                cmd.Parameters.AddWithValue("@SelectedOption", (object)selectedOption ?? DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        public EnquiryResponse SaveEnquiry(EnquiryRequest request)
        {
            using (var conn = CreateOpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(request.SubmissionKey))
                    {
                        const string dupSql = @"
SELECT EnquiryId, CreatedAt
FROM dbo.Enquiries
WHERE SubmissionKey = @SubmissionKey;";

                        using (var dupCmd = new SqlCommand(dupSql, conn, tx))
                        {
                            dupCmd.Parameters.AddWithValue("@SubmissionKey", request.SubmissionKey.Trim());
                            using (var reader = dupCmd.ExecuteReader())
                            {
                                if (reader.Read())
                                {
                                    int existingId = reader.GetInt32(0);
                                    DateTime existingDate = reader.GetDateTime(1);
                                    reader.Close();
                                    tx.Commit();
                                    return new EnquiryResponse
                                    {
                                        Success = true,
                                        EnquiryId = existingId,
                                        Duplicate = true,
                                        CreatedAt = existingDate,
                                        Message = "Your enquiry has already been recorded."
                                    };
                                }
                            }
                        }
                    }

                    const string insertSql = @"
INSERT INTO dbo.Enquiries
(
    ConversationId, Name, Email, Phone, Category, Message,
    DomainId, DomainName, CourseId, CourseName, CourseLevelId, LevelName,
    SubmissionKey, CreatedAt
)
OUTPUT INSERTED.EnquiryId, INSERTED.CreatedAt
VALUES
(
    @ConversationId, @Name, @Email, @Phone, @Category, @Message,
    @DomainId, @DomainName, @CourseId, @CourseName, @CourseLevelId, @LevelName,
    @SubmissionKey, SYSUTCDATETIME()
);";

                    int enquiryId;
                    DateTime createdAt;

                    using (var cmd = new SqlCommand(insertSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@ConversationId", request.ConversationId.HasValue ? (object)request.ConversationId.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@Name", request.Name.Trim());
                        cmd.Parameters.AddWithValue("@Email", request.Email.Trim());
                        cmd.Parameters.AddWithValue("@Phone", request.Phone.Trim());
                        cmd.Parameters.AddWithValue("@Category", request.Category.Trim());
                        cmd.Parameters.AddWithValue("@Message", request.Message.Trim());
                        cmd.Parameters.AddWithValue("@DomainId", (object)request.DomainId ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@DomainName", string.IsNullOrWhiteSpace(request.DomainName) ? (object)DBNull.Value : request.DomainName.Trim());
                        cmd.Parameters.AddWithValue("@CourseId", (object)request.CourseId ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@CourseName", string.IsNullOrWhiteSpace(request.CourseName) ? (object)DBNull.Value : request.CourseName.Trim());
                        cmd.Parameters.AddWithValue("@CourseLevelId", (object)request.CourseLevelId ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@LevelName", string.IsNullOrWhiteSpace(request.LevelName) ? (object)DBNull.Value : request.LevelName.Trim());
                        cmd.Parameters.AddWithValue("@SubmissionKey", string.IsNullOrWhiteSpace(request.SubmissionKey) ? (object)DBNull.Value : request.SubmissionKey.Trim());

                        using (var reader = cmd.ExecuteReader())
                        {
                            reader.Read();
                            enquiryId = reader.GetInt32(0);
                            createdAt = reader.GetDateTime(1);
                        }
                    }

                    tx.Commit();

                    return new EnquiryResponse
                    {
                        Success = true,
                        EnquiryId = enquiryId,
                        Duplicate = false,
                        CreatedAt = createdAt,
                        Message = "Your enquiry has been submitted successfully!"
                    };
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }

        public EnrollmentResponse SaveEnrollment(EnrollmentRequest request)
        {
            using (var conn = CreateOpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(request.SubmissionKey))
                    {
                        const string dupSql = @"
SELECT EnrollmentId, EnrollmentReference, Status, CreatedAt
FROM dbo.Enrollments
WHERE SubmissionKey = @SubmissionKey;";

                        using (var dupCmd = new SqlCommand(dupSql, conn, tx))
                        {
                            dupCmd.Parameters.AddWithValue("@SubmissionKey", request.SubmissionKey.Trim());
                            using (var reader = dupCmd.ExecuteReader())
                            {
                                if (reader.Read())
                                {
                                    var resp = new EnrollmentResponse
                                    {
                                        Success = true,
                                        EnrollmentId = reader.GetInt32(0),
                                        EnrollmentReference = reader.GetString(1),
                                        Status = reader.GetString(2),
                                        CreatedAt = reader.GetDateTime(3),
                                        Duplicate = true,
                                        Message = "Your enrollment request has already been recorded."
                                    };
                                    reader.Close();
                                    tx.Commit();
                                    return resp;
                                }
                            }
                        }
                    }

                    // Verify course exists in SQL Server (SQL Server is source of truth)
                    const string courseSql = @"
SELECT c.CourseName, d.DomainId, d.DomainName, c.Duration
FROM dbo.Courses c
INNER JOIN dbo.Domains d ON d.DomainId = c.DomainId
WHERE c.CourseId = @CourseId AND c.IsActive = 1;";

                    string dbCourseName;
                    int dbDomainId;
                    string dbDomainName;
                    string dbDuration;

                    using (var courseCmd = new SqlCommand(courseSql, conn, tx))
                    {
                        courseCmd.Parameters.AddWithValue("@CourseId", request.CourseId);
                        using (var reader = courseCmd.ExecuteReader())
                        {
                            if (!reader.Read())
                            {
                                throw new ArgumentException("Selected course was not found in the database.");
                            }
                            dbCourseName = reader.GetString(0);
                            dbDomainId = reader.GetInt32(1);
                            dbDomainName = reader.GetString(2);
                            dbDuration = reader.IsDBNull(3) ? null : reader.GetString(3);
                        }
                    }

                    string dbLevelName = request.LevelName;

                    if (request.CourseLevelId.HasValue)
                    {
                        const string levelSql = @"
SELECT LevelName, Duration
FROM dbo.CourseLevels
WHERE CourseLevelId = @CourseLevelId AND CourseId = @CourseId AND IsActive = 1;";

                        using (var levelCmd = new SqlCommand(levelSql, conn, tx))
                        {
                            levelCmd.Parameters.AddWithValue("@CourseLevelId", request.CourseLevelId.Value);
                            levelCmd.Parameters.AddWithValue("@CourseId", request.CourseId);
                            using (var reader = levelCmd.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    throw new ArgumentException("Selected learning level was not found for this course.");
                                }
                                dbLevelName = reader.GetString(0);
                                if (!reader.IsDBNull(1) && !string.IsNullOrWhiteSpace(reader.GetString(1)))
                                {
                                    dbDuration = reader.GetString(1);
                                }
                            }
                        }
                    }

                    string reference = "UST-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" +
                        Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();

                    string normalizedRole = request.Role.Trim();
                    string customRole = string.Equals(normalizedRole, "Other", StringComparison.OrdinalIgnoreCase) &&
                                        !string.IsNullOrWhiteSpace(request.CustomRole)
                        ? request.CustomRole.Trim()
                        : null;

                    const string insertSql = @"
INSERT INTO dbo.Enrollments
(
    EnrollmentReference, ConversationId, DomainId, DomainName,
    CourseId, CourseName, CourseLevelId, LevelName, Duration,
    FullName, Email, Mobile, College, UserRole, CustomRole, StudyYear,
    AdditionalMessage, Status, SubmissionKey, CreatedAt
)
OUTPUT INSERTED.EnrollmentId, INSERTED.CreatedAt
VALUES
(
    @EnrollmentReference, @ConversationId, @DomainId, @DomainName,
    @CourseId, @CourseName, @CourseLevelId, @LevelName, @Duration,
    @FullName, @Email, @Mobile, @College, @UserRole, @CustomRole, @StudyYear,
    @AdditionalMessage, N'Submitted', @SubmissionKey, SYSUTCDATETIME()
);";

                    int enrollmentId;
                    DateTime createdAt;

                    using (var cmd = new SqlCommand(insertSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@EnrollmentReference", reference);
                        cmd.Parameters.AddWithValue("@ConversationId", request.ConversationId.HasValue ? (object)request.ConversationId.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@DomainId", dbDomainId);
                        cmd.Parameters.AddWithValue("@DomainName", dbDomainName);
                        cmd.Parameters.AddWithValue("@CourseId", request.CourseId);
                        cmd.Parameters.AddWithValue("@CourseName", dbCourseName);
                        cmd.Parameters.AddWithValue("@CourseLevelId", (object)request.CourseLevelId ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@LevelName", string.IsNullOrWhiteSpace(dbLevelName) ? "Standard" : dbLevelName.Trim());
                        cmd.Parameters.AddWithValue("@Duration", (object)dbDuration ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@FullName", request.FullName.Trim());
                        cmd.Parameters.AddWithValue("@Email", request.Email.Trim());
                        cmd.Parameters.AddWithValue("@Mobile", request.Mobile.Trim());
                        cmd.Parameters.AddWithValue("@College", request.College.Trim());
                        cmd.Parameters.AddWithValue("@UserRole", normalizedRole);
                        cmd.Parameters.AddWithValue("@CustomRole", (object)customRole ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@StudyYear", request.StudyYear.Trim());
                        cmd.Parameters.AddWithValue("@AdditionalMessage", string.IsNullOrWhiteSpace(request.AdditionalMessage) ? (object)DBNull.Value : request.AdditionalMessage.Trim());
                        cmd.Parameters.AddWithValue("@SubmissionKey", string.IsNullOrWhiteSpace(request.SubmissionKey) ? (object)DBNull.Value : request.SubmissionKey.Trim());

                        using (var reader = cmd.ExecuteReader())
                        {
                            reader.Read();
                            enrollmentId = reader.GetInt32(0);
                            createdAt = reader.GetDateTime(1);
                        }
                    }

                    tx.Commit();

                    return new EnrollmentResponse
                    {
                        Success = true,
                        EnrollmentId = enrollmentId,
                        EnrollmentReference = reference,
                        Status = "Submitted",
                        CreatedAt = createdAt,
                        Duplicate = false,
                        Message = "Your enrollment has been submitted successfully!"
                    };
                }
                catch
                {
                    tx.Rollback();
                    throw;
                }
            }
        }
    }
}
