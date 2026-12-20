using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using AILearningAssistant.Data;
using AILearningAssistant.Models;

namespace AILearningAssistant.Services
{
    public class AssistantConversationService
    {
        private readonly CourseRepository _repo;

        public AssistantConversationService(CourseRepository repo)
        {
            _repo = repo;
        }

        public ChatResponse HandleInteractive(InteractiveChatRequest request)
        {
            var context = _repo.GetOrCreateConversation(request?.ConversationId);
            string action = (request?.Action ?? string.Empty).Trim().ToLowerInvariant();
            string userLabel = string.IsNullOrWhiteSpace(request?.Label) ? action : request.Label.Trim();

            ChatResponse response;

            switch (action)
            {
                case "available_domains":
                    response = BuildAvailableDomainsResponse(context);
                    break;

                case "select_domain":
                    if (!request.DomainId.HasValue)
                    {
                        return BuildErrorResponse(context, "Please select a valid domain.");
                    }
                    response = BuildDomainCoursesResponse(context, request.DomainId.Value);
                    break;

                case "select_course":
                    if (!request.CourseId.HasValue)
                    {
                        return BuildErrorResponse(context, "Please select a valid course.");
                    }
                    response = BuildCourseLevelsResponse(context, request.CourseId.Value);
                    break;

                case "select_level":
                    if (!request.CourseId.HasValue || !request.LevelId.HasValue)
                    {
                        return BuildErrorResponse(context, "Please select a valid course and learning level.");
                    }
                    response = BuildCourseLevelDetailResponse(context, request.CourseId.Value, request.LevelId.Value);
                    break;

                case "enquire":
                    response = BuildOpenEnquiryResponse(context);
                    break;

                case "enroll":
                    response = BuildOpenEnrollmentResponse(context);
                    break;

                default:
                    response = BuildGreetingResponse(context);
                    break;
            }

            _repo.SaveConversationTurn(response.Context, userLabel, action, response.ReplyText);
            return response;
        }

        public ChatResponse HandleMessage(ChatRequest request)
        {
            var context = _repo.GetOrCreateConversation(request?.ConversationId);

            // Sync client-provided context hints if DB context is missing them
            if (request != null)
            {
                if (!context.SelectedDomainId.HasValue && request.SelectedDomainId.HasValue)
                {
                    context.SelectedDomainId = request.SelectedDomainId;
                }
                if (!context.SelectedCourseId.HasValue && request.SelectedCourseId.HasValue)
                {
                    context.SelectedCourseId = request.SelectedCourseId;
                }
                if (!context.SelectedLevelId.HasValue && request.SelectedLevelId.HasValue)
                {
                    context.SelectedLevelId = request.SelectedLevelId;
                }
            }

            string rawMessage = (request?.Message ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(rawMessage))
            {
                return BuildFallbackClarification(context, "Please type or speak your question so I can help you.");
            }

            string normalized = NormalizeInput(rawMessage);
            ChatResponse response = ProcessNormalizedMessage(context, rawMessage, normalized);

            _repo.SaveConversationTurn(response.Context, rawMessage, null, response.ReplyText);
            return response;
        }

        private ChatResponse ProcessNormalizedMessage(ConversationContextDto context, string rawMessage, string normalized)
        {
            // 1. Greeting detection (Hi, Hello, Hey, Good morning/afternoon/evening, Vanakkam)
            if (IsGreeting(normalized))
            {
                return BuildGreetingResponse(context);
            }

            // 2. Enquiry / Enrollment explicit intent
            if (IsEnquiryIntent(normalized))
            {
                return BuildOpenEnquiryResponse(context);
            }

            if (IsEnrollmentIntent(normalized))
            {
                return BuildOpenEnrollmentResponse(context);
            }

            var domains = _repo.GetAvailableDomains();
            var allCourses = _repo.GetAllActiveCourses();

            // 3. Explicit domain availability question ("What domains...", "Available domains", "enna domain")
            if (IsDomainListQuestion(normalized))
            {
                return BuildAvailableDomainsResponse(context);
            }

            // 4. Beginner / Intermediate / Advanced course discovery ("Which beginner courses are available?")
            string requestedLevelToken = DetectLevelKeyword(normalized);
            var explicitCourses = MatchCourses(normalized, allCourses);
            var explicitDomain = MatchDomain(normalized, domains);

            if (!string.IsNullOrEmpty(requestedLevelToken) &&
                explicitCourses.Count == 0 &&
                explicitDomain == null &&
                (IsCourseDiscoveryIntent(normalized) || !context.SelectedCourseId.HasValue))
            {
                return BuildCoursesByLevelDiscoveryResponse(context, requestedLevelToken, allCourses);
            }

            // 5. Explicit domain selection/question ("Do you have courses under Mechanical?", "Tell me about IT courses")
            if (explicitDomain != null && explicitCourses.Count == 0)
            {
                return BuildDomainCoursesResponse(context, explicitDomain.DomainId);
            }

            // 6. Follow-up or explicit course question
            CourseDto targetCourse = null;
            if (explicitCourses.Count == 1)
            {
                targetCourse = explicitCourses[0];
            }
            else if (explicitCourses.Count > 1)
            {
                // If user asked a broad category like "programming" or matched multiple courses
                return BuildMultipleCourseMatchesResponse(context, explicitCourses, rawMessage);
            }
            else if (context.SelectedCourseId.HasValue && IsFollowUpAttributeQuestion(normalized))
            {
                targetCourse = allCourses.FirstOrDefault(c => c.CourseId == context.SelectedCourseId.Value);
            }

            if (targetCourse != null)
            {
                return HandleCourseTargetedQuery(context, targetCourse, normalized, requestedLevelToken);
            }

            // 7. Broad "What courses are available?" or "I want to learn programming"
            if (IsProgrammingInterest(normalized))
            {
                var programmingCourses = allCourses
                    .Where(c => c.DomainSlug == "it" &&
                        (c.CourseName.IndexOf("Programming", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         c.CourseName.IndexOf("Python", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         c.CourseName.IndexOf("Java", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         c.CourseName.IndexOf("Web", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         c.CourseName.IndexOf("PHP", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         c.CourseName.IndexOf("DOTNET", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         c.CourseName.IndexOf("J2EE", StringComparison.OrdinalIgnoreCase) >= 0))
                    .ToList();

                if (programmingCourses.Count > 0)
                {
                    return BuildMultipleCourseMatchesResponse(
                        context,
                        programmingCourses,
                        "Here are our programming courses from SQL Server. Which one would you like to explore?");
                }
            }

            if (IsCourseDiscoveryIntent(normalized))
            {
                return BuildAllCoursesOverviewResponse(context, domains, allCourses);
            }

            // 8. Follow-up question without a selected course
            if (IsFollowUpAttributeQuestion(normalized) && !context.SelectedCourseId.HasValue)
            {
                return BuildFallbackClarification(
                    context,
                    "Could you please let me know which course you are asking about? You can select from our available domains below.");
            }

            // 9. User asked for a specific course or topic that does NOT exist in SQL Server
            if (LooksLikeUnavailableCourseQuery(normalized))
            {
                string unavailableReply =
                    "Sorry, that course is not currently available in our United Soft Tech database. " +
                    "You can explore our available domains or send an enquiry to our team.";
                context.CurrentStep = "course_unavailable";

                return new ChatResponse
                {
                    ConversationId = context.ConversationId,
                    ReplyText = unavailableReply,
                    ReplyHtml = HttpUtility.HtmlEncode(unavailableReply),
                    SpeakText = unavailableReply,
                    UiAction = "show_quick_actions",
                    Context = context,
                    Buttons = DefaultEntryButtons()
                };
            }

            // 10. Short clarification fallback
            return BuildFallbackClarification(
                context,
                "I can help you explore United Soft Tech domains, courses, learning levels, modules, duration, and admissions. Please choose an option below or ask about a specific course.");
        }

        private ChatResponse HandleCourseTargetedQuery(
            ConversationContextDto context,
            CourseDto course,
            string normalized,
            string requestedLevelToken)
        {
            // If course changed, update context and clear previous level selection
            bool courseChanged = !context.SelectedCourseId.HasValue || context.SelectedCourseId.Value != course.CourseId;
            context.SelectedDomainId = course.DomainId;
            context.SelectedDomainName = course.DomainName;
            context.SelectedCourseId = course.CourseId;
            context.SelectedCourseName = course.CourseName;
            if (courseChanged)
            {
                context.SelectedLevelId = null;
                context.SelectedLevelName = null;
            }

            var levels = _repo.GetCourseLevels(course.CourseId);

            // Resolve level if mentioned in message, or reuse context.SelectedLevelId
            CourseLevelDto resolvedLevel = null;
            if (!string.IsNullOrEmpty(requestedLevelToken))
            {
                resolvedLevel = levels.FirstOrDefault(l =>
                    string.Equals(l.LevelName, requestedLevelToken, StringComparison.OrdinalIgnoreCase));

                if (resolvedLevel == null)
                {
                    string availableLevelsText = levels.Count > 0
                        ? string.Join(", ", levels.Select(l => l.DisplayLabel))
                        : "none specified";

                    string msg = levels.Count > 0
                        ? $"<b>{HttpUtility.HtmlEncode(course.CourseName)}</b> does not currently have a <b>{HttpUtility.HtmlEncode(requestedLevelToken)}</b> level in our database. Available learning levels for {HttpUtility.HtmlEncode(course.CourseName)} are: {HttpUtility.HtmlEncode(availableLevelsText)}."
                        : $"Level-specific details are not currently available for <b>{HttpUtility.HtmlEncode(course.CourseName)}</b> in our database.";

                    string plain = StripHtml(msg);
                    context.CurrentStep = "levels";
                    return new ChatResponse
                    {
                        ConversationId = context.ConversationId,
                        ReplyText = plain,
                        ReplyHtml = msg,
                        SpeakText = plain,
                        UiAction = levels.Count > 0 ? "show_levels" : "message",
                        Context = context,
                        Levels = levels
                    };
                }

                context.SelectedLevelId = resolvedLevel.CourseLevelId;
                context.SelectedLevelName = resolvedLevel.LevelName;
            }
            else if (context.SelectedLevelId.HasValue)
            {
                resolvedLevel = levels.FirstOrDefault(l => l.CourseLevelId == context.SelectedLevelId.Value);
            }

            // Suitability for beginners question
            if (IsBeginnerSuitabilityQuestion(normalized))
            {
                var beginnerLevel = levels.FirstOrDefault(l =>
                    string.Equals(l.LevelName, "Beginner", StringComparison.OrdinalIgnoreCase));

                if (beginnerLevel != null)
                {
                    context.SelectedLevelId = beginnerLevel.CourseLevelId;
                    context.SelectedLevelName = beginnerLevel.LevelName;
                    var detail = _repo.GetCourseLevelDetails(course.CourseId, beginnerLevel.CourseLevelId);
                    string text = $"Yes! {course.CourseName} has a Beginner level ({detail.Duration}). {detail.Description}";
                    context.CurrentStep = "course_detail";
                    return new ChatResponse
                    {
                        ConversationId = context.ConversationId,
                        ReplyText = text,
                        ReplyHtml = $"Yes! <b>{HttpUtility.HtmlEncode(course.CourseName)}</b> is suitable for beginners ({HttpUtility.HtmlEncode(detail.Duration)}).<br/>{HttpUtility.HtmlEncode(detail.Description)}",
                        SpeakText = text,
                        UiAction = "show_course_detail",
                        Context = context,
                        CourseDetail = detail,
                        Levels = levels
                    };
                }
                else
                {
                    string supported = levels.Count > 0
                        ? string.Join(", ", levels.Select(l => l.DisplayLabel))
                        : "not specified";
                    string text = $"{course.CourseName} does not currently list a Beginner level in our database. Supported levels for {course.CourseName}: {supported}.";
                    context.CurrentStep = "levels";
                    return new ChatResponse
                    {
                        ConversationId = context.ConversationId,
                        ReplyText = text,
                        ReplyHtml = HttpUtility.HtmlEncode(text),
                        SpeakText = text,
                        UiAction = levels.Count > 0 ? "show_levels" : "message",
                        Context = context,
                        Levels = levels
                    };
                }
            }

            // Duration question
            if (IsDurationQuestion(normalized))
            {
                if (resolvedLevel != null)
                {
                    string duration = !string.IsNullOrWhiteSpace(resolvedLevel.Duration) ? resolvedLevel.Duration : course.Duration;
                    string text = $"The {course.CourseName} ({resolvedLevel.DisplayLabel}) course has a duration of {duration}.";
                    context.CurrentStep = "course_detail";
                    return new ChatResponse
                    {
                        ConversationId = context.ConversationId,
                        ReplyText = text,
                        ReplyHtml = $"The <b>{HttpUtility.HtmlEncode(course.CourseName)}</b> ({HttpUtility.HtmlEncode(resolvedLevel.DisplayLabel)}) course has a duration of <b>{HttpUtility.HtmlEncode(duration)}</b>.",
                        SpeakText = text,
                        UiAction = "message",
                        Context = context,
                        Buttons = CourseActionButtons(course.CourseId, resolvedLevel.CourseLevelId)
                    };
                }

                if (levels.Count > 0)
                {
                    var parts = levels.Select(l => $"{l.DisplayLabel}: {(!string.IsNullOrWhiteSpace(l.Duration) ? l.Duration : course.Duration)}");
                    string text = $"{course.CourseName} duration by learning level: {string.Join("; ", parts)}. Which learning level would you like to view?";
                    context.CurrentStep = "levels";
                    return new ChatResponse
                    {
                        ConversationId = context.ConversationId,
                        ReplyText = text,
                        ReplyHtml = $"<b>{HttpUtility.HtmlEncode(course.CourseName)}</b> duration by level: {HttpUtility.HtmlEncode(string.Join("; ", parts))}. Please select a level below for full details.",
                        SpeakText = text,
                        UiAction = "show_levels",
                        Context = context,
                        Levels = levels
                    };
                }

                string fallbackDur = !string.IsNullOrWhiteSpace(course.Duration)
                    ? $"The duration of {course.CourseName} is {course.Duration}."
                    : $"Duration details for {course.CourseName} are not currently available in our database.";
                return new ChatResponse
                {
                    ConversationId = context.ConversationId,
                    ReplyText = fallbackDur,
                    ReplyHtml = HttpUtility.HtmlEncode(fallbackDur),
                    SpeakText = fallbackDur,
                    UiAction = "message",
                    Context = context
                };
            }

            // Modules / Syllabus question
            if (IsModulesOrSyllabusQuestion(normalized))
            {
                CourseDetailDto detail = resolvedLevel != null
                    ? _repo.GetCourseLevelDetails(course.CourseId, resolvedLevel.CourseLevelId)
                    : _repo.GetCourseById(course.CourseId);

                if (detail == null || ((detail.Modules == null || detail.Modules.Count == 0) && string.IsNullOrWhiteSpace(detail.Syllabus)))
                {
                    string unavailable = $"Module and syllabus information for {course.CourseName} is not currently available in SQL Server.";
                    return new ChatResponse
                    {
                        ConversationId = context.ConversationId,
                        ReplyText = unavailable,
                        ReplyHtml = HttpUtility.HtmlEncode(unavailable),
                        SpeakText = unavailable,
                        UiAction = "message",
                        Context = context
                    };
                }

                string levelLabel = resolvedLevel != null ? $" ({resolvedLevel.DisplayLabel})" : string.Empty;
                var sbHtml = new StringBuilder();
                var sbSpeak = new StringBuilder();

                sbHtml.Append($"<b>{HttpUtility.HtmlEncode(course.CourseName)}{HttpUtility.HtmlEncode(levelLabel)}</b> covers <b>{detail.Modules.Count}</b> modules:");
                sbSpeak.Append($"{course.CourseName}{levelLabel} covers {detail.Modules.Count} modules. ");

                if (!string.IsNullOrWhiteSpace(detail.Syllabus))
                {
                    sbHtml.Append($"<div style='margin-top:6px;'>{HttpUtility.HtmlEncode(detail.Syllabus)}</div>");
                    sbSpeak.Append(detail.Syllabus + " ");
                }

                if (detail.Modules != null && detail.Modules.Count > 0)
                {
                    sbHtml.Append("<ul class='course-detail-list' style='margin-top:8px;'>");
                    foreach (var m in detail.Modules)
                    {
                        sbHtml.Append($"<li><strong>Module {m.ModuleOrder}:</strong> {HttpUtility.HtmlEncode(m.ModuleName)}</li>");
                    }
                    sbHtml.Append("</ul>");

                    var topNames = detail.Modules.Take(5).Select(m => m.ModuleName);
                    sbSpeak.Append("Key modules include: " + string.Join(", ", topNames));
                    if (detail.Modules.Count > 5)
                    {
                        sbSpeak.Append($", and {detail.Modules.Count - 5} more modules shown on screen.");
                    }
                }

                context.CurrentStep = "course_modules";
                string html = sbHtml.ToString();
                return new ChatResponse
                {
                    ConversationId = context.ConversationId,
                    ReplyText = StripHtml(html),
                    ReplyHtml = html,
                    SpeakText = sbSpeak.ToString(),
                    UiAction = "message",
                    Context = context,
                    CourseDetail = detail,
                    Buttons = CourseActionButtons(course.CourseId, resolvedLevel?.CourseLevelId)
                };
            }

            // Prerequisites / Learning Outcomes question
            if (IsPrerequisitesOrOutcomesQuestion(normalized))
            {
                CourseDetailDto detail = resolvedLevel != null
                    ? _repo.GetCourseLevelDetails(course.CourseId, resolvedLevel.CourseLevelId)
                    : _repo.GetCourseById(course.CourseId);

                bool asksPrereq = normalized.Contains("prerequisit") || normalized.Contains("eligibility") || normalized.Contains("requirement");
                bool asksOutcomes = normalized.Contains("outcome") || normalized.Contains("benefit") || normalized.Contains("learn");

                var parts = new List<string>();
                if (asksPrereq)
                {
                    parts.Add(!string.IsNullOrWhiteSpace(detail?.Prerequisites)
                        ? $"Prerequisites for {course.CourseName}: {detail.Prerequisites}"
                        : $"Prerequisites are not currently specified in SQL Server for {course.CourseName}.");
                }
                if (asksOutcomes || !asksPrereq)
                {
                    parts.Add(!string.IsNullOrWhiteSpace(detail?.LearningOutcomes)
                        ? $"Learning Outcomes for {course.CourseName}: {detail.LearningOutcomes}"
                        : $"Learning outcomes are not currently specified in SQL Server for {course.CourseName}.");
                }

                string msg = string.Join(" ", parts);
                return new ChatResponse
                {
                    ConversationId = context.ConversationId,
                    ReplyText = msg,
                    ReplyHtml = HttpUtility.HtmlEncode(msg),
                    SpeakText = msg,
                    UiAction = "message",
                    Context = context
                };
            }

            // If a specific level was already requested or resolved, show full course+level details
            if (resolvedLevel != null)
            {
                return BuildCourseLevelDetailResponse(context, course.CourseId, resolvedLevel.CourseLevelId);
            }

            // Otherwise show available learning levels for the selected course
            return BuildCourseLevelsResponse(context, course.CourseId);
        }

        private ChatResponse BuildGreetingResponse(ConversationContextDto context)
        {
            string reply = "Hello! Welcome to United Soft Tech. What would you like to explore today?";
            context.CurrentStep = "greeting";

            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = reply,
                ReplyHtml = HttpUtility.HtmlEncode(reply),
                SpeakText = reply,
                UiAction = "show_quick_actions",
                Context = context,
                Buttons = DefaultEntryButtons()
            };
        }

        private ChatResponse BuildAvailableDomainsResponse(ConversationContextDto context)
        {
            var domains = _repo.GetAvailableDomains();
            context.CurrentStep = "domains";

            if (domains.Count == 0)
            {
                string emptyMsg = "No course domains are currently available in our database.";
                return new ChatResponse
                {
                    ConversationId = context.ConversationId,
                    ReplyText = emptyMsg,
                    ReplyHtml = HttpUtility.HtmlEncode(emptyMsg),
                    SpeakText = emptyMsg,
                    UiAction = "message",
                    Context = context
                };
            }

            string reply = $"We currently have {domains.Count} available domains at United Soft Tech. Please select a domain to explore its courses.";
            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = reply,
                ReplyHtml = $"We currently have <b>{domains.Count}</b> available domains at United Soft Tech. Please select a domain to explore.",
                SpeakText = reply,
                UiAction = "show_domains",
                Context = context,
                Domains = domains
            };
        }

        private ChatResponse BuildDomainCoursesResponse(ConversationContextDto context, int domainId)
        {
            var domain = _repo.GetDomainById(domainId);
            if (domain == null)
            {
                return BuildErrorResponse(context, "The selected domain is not currently available.");
            }

            var courses = _repo.GetCoursesByDomain(domainId);
            context.SelectedDomainId = domain.DomainId;
            context.SelectedDomainName = domain.DomainName;
            context.SelectedCourseId = null;
            context.SelectedCourseName = null;
            context.SelectedLevelId = null;
            context.SelectedLevelName = null;
            context.CurrentStep = "domain_courses";

            if (courses.Count == 0)
            {
                string emptyMsg = $"No courses are currently available under {domain.DomainName}.";
                return new ChatResponse
                {
                    ConversationId = context.ConversationId,
                    ReplyText = emptyMsg,
                    ReplyHtml = HttpUtility.HtmlEncode(emptyMsg),
                    SpeakText = emptyMsg,
                    UiAction = "message",
                    Context = context
                };
            }

            string reply = $"Great! Here are the available courses under {domain.DomainName}.";
            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = reply,
                ReplyHtml = $"Great! Here are the available courses under <b>{HttpUtility.HtmlEncode(domain.DomainName)}</b>.",
                SpeakText = reply,
                UiAction = "show_courses",
                Context = context,
                Courses = courses
            };
        }

        private ChatResponse BuildCourseLevelsResponse(ConversationContextDto context, int courseId)
        {
            var course = _repo.GetCourseById(courseId);
            if (course == null)
            {
                return BuildErrorResponse(context, "The requested course was not found in SQL Server.");
            }

            context.SelectedDomainId = course.DomainId;
            context.SelectedDomainName = course.DomainName;
            context.SelectedCourseId = course.CourseId;
            context.SelectedCourseName = course.CourseName;
            context.SelectedLevelId = null;
            context.SelectedLevelName = null;
            context.CurrentStep = "course_levels";

            var levels = course.SupportedLevels ?? new List<CourseLevelDto>();
            if (levels.Count == 0)
            {
                string msg = $"Level-specific details are not currently available for {course.CourseName} in SQL Server. Here is the course overview we have on record.";
                return new ChatResponse
                {
                    ConversationId = context.ConversationId,
                    ReplyText = msg,
                    ReplyHtml = HttpUtility.HtmlEncode(msg),
                    SpeakText = msg,
                    UiAction = "show_course_detail",
                    Context = context,
                    CourseDetail = course
                };
            }

            string levelNames = string.Join(", ", levels.Select(l => l.DisplayLabel));
            string reply = $"You selected {course.CourseName}. Supported learning levels are {levelNames}. Which learning level would you prefer?";
            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = reply,
                ReplyHtml = $"You selected <b>{HttpUtility.HtmlEncode(course.CourseName)}</b>. Which learning level would you prefer?",
                SpeakText = reply,
                UiAction = "show_levels",
                Context = context,
                Levels = levels
            };
        }

        private ChatResponse BuildCourseLevelDetailResponse(ConversationContextDto context, int courseId, int levelId)
        {
            var detail = _repo.GetCourseLevelDetails(courseId, levelId);
            if (detail == null)
            {
                return BuildErrorResponse(context, "The requested learning level details are not currently available for this course in SQL Server.");
            }

            context.SelectedDomainId = detail.DomainId;
            context.SelectedDomainName = detail.DomainName;
            context.SelectedCourseId = detail.CourseId;
            context.SelectedCourseName = detail.CourseName;
            context.SelectedLevelId = detail.CourseLevelId;
            context.SelectedLevelName = detail.LevelName;
            context.CurrentStep = "course_detail";

            var speak = new StringBuilder();
            speak.Append($"Here are the verified details for {detail.CourseName} at the {detail.LevelDisplayLabel} level under {detail.DomainName}. ");
            if (!string.IsNullOrWhiteSpace(detail.Duration))
            {
                speak.Append($"The duration is {detail.Duration}. ");
            }
            if (!string.IsNullOrWhiteSpace(detail.Description))
            {
                speak.Append(detail.Description + " ");
            }
            if (detail.Modules != null && detail.Modules.Count > 0)
            {
                speak.Append($"It includes {detail.Modules.Count} modules displayed below, starting with {string.Join(", ", detail.Modules.Take(3).Select(m => m.ModuleName))}. ");
            }
            speak.Append("You can ask follow-up questions about duration or modules, or click Enroll Now.");

            string htmlMsg = $"Here is your <b>{HttpUtility.HtmlEncode(detail.CourseName)}</b> ({HttpUtility.HtmlEncode(detail.LevelDisplayLabel)}) course breakdown from SQL Server.";

            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = speak.ToString(),
                ReplyHtml = htmlMsg,
                SpeakText = speak.ToString(),
                UiAction = "show_course_detail",
                Context = context,
                CourseDetail = detail,
                Levels = detail.SupportedLevels
            };
        }

        private ChatResponse BuildCoursesByLevelDiscoveryResponse(
            ConversationContextDto context,
            string levelName,
            List<CourseDto> allCourses)
        {
            var matching = allCourses
                .Where(c => c.SupportedLevels.Any(l =>
                    string.Equals(l.LevelName, levelName, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            if (matching.Count == 0)
            {
                string none = $"No courses are currently available at the {levelName} level in SQL Server.";
                return new ChatResponse
                {
                    ConversationId = context.ConversationId,
                    ReplyText = none,
                    ReplyHtml = HttpUtility.HtmlEncode(none),
                    SpeakText = none,
                    UiAction = "message",
                    Context = context
                };
            }

            context.CurrentStep = "courses_by_level";
            string reply = $"We found {matching.Count} courses offering the {levelName} level. Please select a course below.";
            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = reply,
                ReplyHtml = $"We found <b>{matching.Count}</b> courses offering the <b>{HttpUtility.HtmlEncode(levelName)}</b> level:",
                SpeakText = reply,
                UiAction = "show_courses",
                Context = context,
                Courses = matching
            };
        }

        private ChatResponse BuildMultipleCourseMatchesResponse(
            ConversationContextDto context,
            List<CourseDto> matches,
            string prompt)
        {
            context.CurrentStep = "course_disambiguation";
            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = prompt,
                ReplyHtml = HttpUtility.HtmlEncode(prompt),
                SpeakText = prompt,
                UiAction = "show_courses",
                Context = context,
                Courses = matches
            };
        }

        private ChatResponse BuildAllCoursesOverviewResponse(
            ConversationContextDto context,
            List<DomainDto> domains,
            List<CourseDto> allCourses)
        {
            context.CurrentStep = "domains";
            string reply = $"We currently offer {allCourses.Count} courses across {domains.Count} domains at United Soft Tech. Please select a domain below to view its courses.";
            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = reply,
                ReplyHtml = $"We currently offer <b>{allCourses.Count}</b> courses across <b>{domains.Count}</b> domains. Select a domain below to view its courses:",
                SpeakText = reply,
                UiAction = "show_domains",
                Context = context,
                Domains = domains
            };
        }

        private ChatResponse BuildOpenEnquiryResponse(ConversationContextDto context)
        {
            context.CurrentStep = "enquiry";
            string coursePart = !string.IsNullOrWhiteSpace(context.SelectedCourseName)
                ? $" for {context.SelectedCourseName}"
                : string.Empty;
            string reply = $"Sure! Please fill in your enquiry details{coursePart} in the form that just opened, and our team will reach out to you.";

            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = reply,
                ReplyHtml = HttpUtility.HtmlEncode(reply),
                SpeakText = reply,
                UiAction = "open_enquiry",
                Context = context
            };
        }

        private ChatResponse BuildOpenEnrollmentResponse(ConversationContextDto context)
        {
            if (context.SelectedCourseId.HasValue)
            {
                CourseDetailDto detail = context.SelectedLevelId.HasValue
                    ? _repo.GetCourseLevelDetails(context.SelectedCourseId.Value, context.SelectedLevelId.Value)
                    : _repo.GetCourseById(context.SelectedCourseId.Value);

                if (detail != null)
                {
                    if (!detail.CourseLevelId.HasValue && detail.SupportedLevels != null && detail.SupportedLevels.Count > 1)
                    {
                        string chooseLevel = $"Please select your preferred learning level for {detail.CourseName} before enrolling.";
                        return new ChatResponse
                        {
                            ConversationId = context.ConversationId,
                            ReplyText = chooseLevel,
                            ReplyHtml = $"Please select your preferred learning level for <b>{HttpUtility.HtmlEncode(detail.CourseName)}</b> before enrolling.",
                            SpeakText = chooseLevel,
                            UiAction = "show_levels",
                            Context = context,
                            Levels = detail.SupportedLevels
                        };
                    }

                    if (!detail.CourseLevelId.HasValue && detail.SupportedLevels != null && detail.SupportedLevels.Count == 1)
                    {
                        detail = _repo.GetCourseLevelDetails(detail.CourseId, detail.SupportedLevels[0].CourseLevelId);
                        context.SelectedLevelId = detail.CourseLevelId;
                        context.SelectedLevelName = detail.LevelName;
                    }

                    context.CurrentStep = "enrollment";
                    string reply = $"Opening the enrollment form for {detail.CourseName}" +
                        (!string.IsNullOrWhiteSpace(detail.LevelDisplayLabel) ? $" ({detail.LevelDisplayLabel})" : string.Empty) + ".";

                    return new ChatResponse
                    {
                        ConversationId = context.ConversationId,
                        ReplyText = reply,
                        ReplyHtml = HttpUtility.HtmlEncode(reply),
                        SpeakText = reply,
                        UiAction = "open_enrollment",
                        Context = context,
                        CourseDetail = detail
                    };
                }
            }

            var domains = _repo.GetAvailableDomains();
            string msg = "I would be happy to help you enroll! Please select a domain first to choose your course.";
            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = msg,
                ReplyHtml = HttpUtility.HtmlEncode(msg),
                SpeakText = msg,
                UiAction = "show_quick_actions",
                Context = context,
                Buttons = DefaultEntryButtons(),
                Domains = domains
            };
        }

        private ChatResponse BuildFallbackClarification(ConversationContextDto context, string message)
        {
            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = message,
                ReplyHtml = HttpUtility.HtmlEncode(message),
                SpeakText = message,
                UiAction = "show_quick_actions",
                Context = context,
                Buttons = DefaultEntryButtons()
            };
        }

        private ChatResponse BuildErrorResponse(ConversationContextDto context, string message)
        {
            return new ChatResponse
            {
                ConversationId = context.ConversationId,
                ReplyText = message,
                ReplyHtml = HttpUtility.HtmlEncode(message),
                SpeakText = message,
                UiAction = "message",
                Context = context
            };
        }

        private static List<ButtonOptionDto> DefaultEntryButtons()
        {
            return new List<ButtonOptionDto>
            {
                new ButtonOptionDto { Type = "action", Label = "Available Domains", Value = "available_domains", Primary = false }
            };
        }

        private static List<ButtonOptionDto> CourseActionButtons(int courseId, int? levelId)
        {
            return new List<ButtonOptionDto>
            {
                new ButtonOptionDto { Type = "action", Label = "Enroll Now", Value = "enroll", Id = courseId, Primary = true },
                new ButtonOptionDto { Type = "action", Label = "Available Domains", Value = "available_domains", Primary = false }
            };
        }

        // =========================================================================
        // NLU / STT Normalization & Matching Helpers (English + Thanglish)
        // =========================================================================

        private static string NormalizeInput(string input)
        {
            string s = " " + input.ToLowerInvariant() + " ";
            s = Regex.Replace(s, @"[^\w\s\+\#\.]", " ");
            s = Regex.Replace(s, @"\s+", " ").Trim();

            // Common STT & Thanglish normalization
            var replacements = new Dictionary<string, string>
            {
                { "pythan", "python" },
                { "pyton", "python" },
                { "pithon", "python" },
                { "jaava", "java" },
                { "jawa", "java" },
                { "j 2 e e", "j2ee" },
                { "dot net", "dotnet" },
                { ".net", "dotnet" },
                { "c sharp", "dotnet" },
                { "c#", "dotnet" },
                { "c plus plus", "c++" },
                { "cpp", "c++" },
                { "solid works", "solidworks" },
                { "staad pro", "staad.pro" },
                { "stad pro", "staad.pro" },
                { "auto cad", "autocad" },
                { "ansis", "ansys" },
                { "cybersecurity", "cyber security" },
                { "ai ml", "artificial intelligence machine learning" },
                { "ai & ml", "artificial intelligence machine learning" },
                { "ai and ml", "artificial intelligence machine learning" },
                { "it infra", "it infrastructure" },
                { "evlo", "duration" },
                { "evalo", "duration" },
                { "ethana masam", "duration" },
                { "ethana month", "duration" },
                { "pannanum", "want to" },
                { "padikanum", "want to learn" },
                { "kathukanum", "want to learn" },
                { "vanakkam", "hello" },
                { "hai", "hi" },
                { "hii", "hi" },
                { "helo", "hello" }
            };

            foreach (var kvp in replacements)
            {
                s = Regex.Replace(s, @"(^|\s)" + Regex.Escape(kvp.Key) + @"(\s|$)", "$1" + kvp.Value + "$2");
            }

            return Regex.Replace(s, @"\s+", " ").Trim();
        }

        private static bool IsGreeting(string normalized)
        {
            return Regex.IsMatch(normalized, @"^(hi|hello|hey|good morning|good afternoon|good evening|hola|namaste)(\s+(there|all|sir|madam|assistant|bot))?$");
        }

        private static bool IsDomainListQuestion(string normalized)
        {
            return Regex.IsMatch(normalized, @"\b(available domains|domains|which areas|which fields|what domains|show domains)\b") &&
                   !Regex.IsMatch(normalized, @"\b(mechanical|civil|circuit|infrastructure)\b");
        }

        private static bool IsEnquiryIntent(string normalized)
        {
            return Regex.IsMatch(normalized, @"\b(enquir|enquiry|inquir|contact|call back|callback|speak to|counsellor|counselor)\b");
        }

        private static bool IsEnrollmentIntent(string normalized)
        {
            return Regex.IsMatch(normalized, @"\b(enrol|enroll|enrollment|enrolment|admission|admit|register|registration|join|apply|book a seat)\b");
        }

        private static bool IsCourseDiscoveryIntent(string normalized)
        {
            return Regex.IsMatch(normalized, @"\b(what courses|which courses|courses available|available courses|all courses|list of courses|what do you offer|courses do you offer|courses you offer|which beginner|beginner courses|intermediate courses|advanced courses|enna courses|enna course)\b") ||
                   normalized == "courses" || normalized == "course";
        }

        private static bool IsProgrammingInterest(string normalized)
        {
            return Regex.IsMatch(normalized, @"\b(learn programming|programming courses|coding courses|software courses|want to learn coding|want to learn programming)\b");
        }

        private static bool IsFollowUpAttributeQuestion(string normalized)
        {
            return IsDurationQuestion(normalized) ||
                   IsModulesOrSyllabusQuestion(normalized) ||
                   IsPrerequisitesOrOutcomesQuestion(normalized) ||
                   IsBeginnerSuitabilityQuestion(normalized);
        }

        private static bool IsDurationQuestion(string normalized)
        {
            return Regex.IsMatch(normalized, @"\b(duration|how long|length|months|weeks|hours|timing)\b");
        }

        private static bool IsModulesOrSyllabusQuestion(string normalized)
        {
            return Regex.IsMatch(normalized, @"\b(module|modules|syllabus|syllabi|curriculum|topics|outline|contents)\b");
        }

        private static bool IsPrerequisitesOrOutcomesQuestion(string normalized)
        {
            return Regex.IsMatch(normalized, @"\b(prerequisit|pre-requisit|eligibility|outcome|outcomes|what will i learn)\b");
        }

        private static bool IsBeginnerSuitabilityQuestion(string normalized)
        {
            return Regex.IsMatch(normalized, @"\b(suitable for beginner|good for beginner|for beginners|fresher|no prior experience)\b");
        }

        private static bool LooksLikeUnavailableCourseQuery(string normalized)
        {
            return Regex.IsMatch(normalized, @"\b(do you offer|do you have|do you teach|is there|tell me about|want to learn|course|training|iruka|kidaikuma)\b");
        }

        private static string DetectLevelKeyword(string normalized)
        {
            if (Regex.IsMatch(normalized, @"\b(beginner|basic|basics|fresher|starting|level 1)\b"))
                return "Beginner";
            if (Regex.IsMatch(normalized, @"\b(intermediate|moderate|medium|level 2)\b"))
                return "Intermediate";
            if (Regex.IsMatch(normalized, @"\b(advanced|expert|pro|level 3)\b"))
                return "Advanced";
            return null;
        }

        private static DomainDto MatchDomain(string normalized, List<DomainDto> domains)
        {
            // Check longer domain names first so "it infrastructure" matches before "it"
            foreach (var d in domains.OrderByDescending(x => x.DomainName.Length))
            {
                string nameNorm = d.DomainName.ToLowerInvariant();
                string slugNorm = d.DomainSlug.ToLowerInvariant().Replace("-", " ");

                if (nameNorm == "it" || slugNorm == "it")
                {
                    // Avoid treating English pronoun "it" (e.g., "duration of it", "about it") as the IT domain
                    bool explicitItDomain =
                        normalized == "it" ||
                        Regex.IsMatch(normalized, @"\b(it domain|it course|it courses|under it|information technology)\b") ||
                        Regex.IsMatch(normalized, @"\b(courses under|courses in|explore)\s+it\b");
                    if (explicitItDomain)
                    {
                        return d;
                    }
                    continue;
                }

                if (Regex.IsMatch(normalized, @"\b" + Regex.Escape(nameNorm) + @"\b") ||
                    Regex.IsMatch(normalized, @"\b" + Regex.Escape(slugNorm) + @"\b"))
                {
                    return d;
                }
            }
            return null;
        }

        private static List<CourseDto> MatchCourses(string normalized, List<CourseDto> courses)
        {
            var stopWords = new HashSet<string>
            {
                "do", "you", "offer", "have", "any", "course", "courses", "program", "programs",
                "training", "tell", "me", "about", "what", "is", "the", "of", "for", "in", "under",
                "duration", "module", "modules", "syllabus", "explain", "available", "beginner",
                "intermediate", "moderate", "advanced", "level", "levels", "suitable", "beginners",
                "want", "to", "learn", "please", "and", "with", "iruka", "kidaikuma", "sollu", "this"
            };

            var queryWords = Regex.Split(normalized, @"\s+")
                .Where(w => w.Length > 0 && !stopWords.Contains(w))
                .ToList();

            var scored = new List<(CourseDto Course, int Score)>();

            foreach (var c in courses)
            {
                string cname = c.CourseName.ToLowerInvariant();
                string cnameClean = Regex.Replace(cname, @"[^\w\s\+\#\.]", " ").Trim();
                cnameClean = Regex.Replace(cnameClean, @"\s+", " ");

                int score = 0;

                // Exact or full substring match of course name
                if (normalized.Contains(cnameClean) || Regex.IsMatch(normalized, @"\b" + Regex.Escape(cnameClean) + @"\b"))
                {
                    score += 100;
                }
                else
                {
                    // Short/primary alias matches (careful to avoid "c" matching "c++" or vice versa)
                    if (cnameClean == "c programming" && Regex.IsMatch(normalized, @"(^|\s)c(\s+programming)?(\s|$)"))
                        score += 80;
                    else if (cnameClean == "c++ programming" && (normalized.Contains("c++") || normalized.Contains("cpp")))
                        score += 85;
                    else if (cnameClean == "python programming" && Regex.IsMatch(normalized, @"\bpython\b"))
                        score += 85;
                    else if (cnameClean == "java programming" && Regex.IsMatch(normalized, @"\bjava\b") && !normalized.Contains("j2ee") && !normalized.Contains("javascript"))
                        score += 85;
                    else if (cnameClean == "full stack web development" && Regex.IsMatch(normalized, @"\b(full stack|web development|web dev)\b"))
                        score += 80;
                    else if (cnameClean == "artificial intelligence with machine learning" && Regex.IsMatch(normalized, @"\b(artificial intelligence|machine learning)\b"))
                        score += 80;
                    else if (cnameClean == "cyber security with ethical hacking" && Regex.IsMatch(normalized, @"\b(cyber security|ethical hacking)\b"))
                        score += 80;
                    else if (cnameClean == "android application development" && Regex.IsMatch(normalized, @"\bandroid\b"))
                        score += 80;
                    else if (cnameClean == "diploma in computer application" && Regex.IsMatch(normalized, @"\b(dca|diploma in computer)\b"))
                        score += 80;
                    else if (cnameClean == "hardware & networking" && Regex.IsMatch(normalized, @"\b(hardware|networking)\b"))
                        score += 75;
                    else
                    {
                        var courseWords = Regex.Split(cnameClean, @"\s+")
                            .Where(w => w.Length > 1 && w != "programming" && w != "development" && w != "design" && w != "application" && w != "with" && w != "in" && w != "and")
                            .ToList();

                        int hits = queryWords.Count(qw => courseWords.Any(cw => cw == qw || (qw.Length >= 4 && cw.StartsWith(qw))));
                        if (hits > 0 && courseWords.Count > 0)
                        {
                            score += hits * 30;
                        }
                    }
                }

                if (score > 0)
                {
                    scored.Add((c, score));
                }
            }

            if (scored.Count == 0) return new List<CourseDto>();

            int topScore = scored.Max(s => s.Score);
            return scored
                .Where(s => s.Score >= topScore - 15 && s.Score >= 30)
                .OrderByDescending(s => s.Score)
                .Select(s => s.Course)
                .ToList();
        }

        private static string StripHtml(string html)
        {
            if (string.IsNullOrEmpty(html)) return string.Empty;
            string stripped = Regex.Replace(html, "<.*?>", " ");
            stripped = HttpUtility.HtmlDecode(stripped);
            return Regex.Replace(stripped, @"\s+", " ").Trim();
        }
    }
}
