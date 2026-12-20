using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Mail;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Routing;
using AILearningAssistant.Data;
using AILearningAssistant.Models;
using AILearningAssistant.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace AILearningAssistant.Api
{
    public class AssistantApiRouteHandler : IRouteHandler
    {
        private readonly string _endpoint;

        public AssistantApiRouteHandler(string endpoint)
        {
            _endpoint = endpoint;
        }

        public IHttpHandler GetHttpHandler(RequestContext requestContext)
        {
            return new AssistantApiHttpHandler(_endpoint, requestContext.RouteData);
        }
    }

    public class AssistantApiHttpHandler : IHttpHandler
    {
        private readonly string _endpoint;
        private readonly RouteData _routeData;

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            NullValueHandling = NullValueHandling.Ignore
        };

        public AssistantApiHttpHandler(string endpoint, RouteData routeData)
        {
            _endpoint = endpoint;
            _routeData = routeData;
        }

        public bool IsReusable => false;

        public void ProcessRequest(HttpContext context)
        {
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Cache.SetCacheability(HttpCacheability.NoCache);
            context.Response.Cache.SetNoStore();

            string method = context.Request.HttpMethod.ToUpperInvariant();
            if (method == "OPTIONS")
            {
                context.Response.StatusCode = 204;
                return;
            }

            try
            {
                var repo = new CourseRepository();

                switch (_endpoint)
                {
                    case "domains":
                        RequireMethod(method, "GET");
                        WriteJson(context, 200, new { domains = repo.GetAvailableDomains() });
                        break;

                    case "domain-courses":
                        RequireMethod(method, "GET");
                        int domainId = ParseRequiredRouteInt("domainId");
                        var domain = repo.GetDomainById(domainId);
                        if (domain == null)
                        {
                            WriteError(context, 404, "Domain not found.");
                            return;
                        }
                        var domainCourses = repo.GetCoursesByDomain(domainId);
                        WriteJson(context, 200, new { domain, courses = domainCourses });
                        break;

                    case "course":
                        RequireMethod(method, "GET");
                        int courseId = ParseRequiredRouteInt("courseId");
                        var course = repo.GetCourseById(courseId);
                        if (course == null)
                        {
                            WriteError(context, 404, "Course not found.");
                            return;
                        }
                        WriteJson(context, 200, new { course });
                        break;

                    case "course-levels":
                        RequireMethod(method, "GET");
                        int levelCourseId = ParseRequiredRouteInt("courseId");
                        var levelCourse = repo.GetCourseById(levelCourseId);
                        if (levelCourse == null)
                        {
                            WriteError(context, 404, "Course not found.");
                            return;
                        }
                        var levels = repo.GetCourseLevels(levelCourseId);
                        WriteJson(context, 200, new { courseId = levelCourseId, courseName = levelCourse.CourseName, domainName = levelCourse.DomainName, levels });
                        break;

                    case "course-level-detail":
                        RequireMethod(method, "GET");
                        int detailCourseId = ParseRequiredRouteInt("courseId");
                        int levelId = ParseRequiredRouteInt("levelId");
                        var detail = repo.GetCourseLevelDetails(detailCourseId, levelId);
                        if (detail == null)
                        {
                            WriteError(context, 404, "Course level details not found.");
                            return;
                        }
                        WriteJson(context, 200, new { courseDetail = detail });
                        break;

                    case "chat":
                        RequireMethod(method, "POST");
                        var chatReq = ReadJsonBody<ChatRequest>(context) ?? new ChatRequest();
                        var chatService = new AssistantConversationService(repo);
                        var chatResp = chatService.HandleMessage(chatReq);
                        WriteJson(context, 200, chatResp);
                        break;

                    case "chat-interactive":
                        RequireMethod(method, "POST");
                        var interReq = ReadJsonBody<InteractiveChatRequest>(context) ?? new InteractiveChatRequest();
                        var interService = new AssistantConversationService(repo);
                        var interResp = interService.HandleInteractive(interReq);
                        WriteJson(context, 200, interResp);
                        break;

                    case "enquiries":
                        RequireMethod(method, "POST");
                        var enqReq = ReadJsonBody<EnquiryRequest>(context);
                        var enqErrors = ValidateEnquiry(enqReq);
                        if (enqErrors.Count > 0)
                        {
                            WriteJson(context, 400, new { success = false, message = string.Join(" ", enqErrors), errors = enqErrors });
                            return;
                        }
                        var enqResp = repo.SaveEnquiry(enqReq);
                        WriteJson(context, enqResp.Duplicate ? 200 : 201, enqResp);
                        break;

                    case "enrollments":
                        RequireMethod(method, "POST");
                        var enrollReq = ReadJsonBody<EnrollmentRequest>(context);
                        var enrollErrors = ValidateEnrollment(enrollReq);
                        if (enrollErrors.Count > 0)
                        {
                            WriteJson(context, 400, new { success = false, message = string.Join(" ", enrollErrors), errors = enrollErrors });
                            return;
                        }
                        var enrollResp = repo.SaveEnrollment(enrollReq);
                        WriteJson(context, enrollResp.Duplicate ? 200 : 201, enrollResp);
                        break;

                    default:
                        WriteError(context, 404, "API endpoint not found.");
                        break;
                }
            }
            catch (MethodNotAllowedException ex)
            {
                WriteError(context, 405, ex.Message);
            }
            catch (ArgumentException ex)
            {
                WriteError(context, 400, ex.Message);
            }
            catch (Exception ex)
            {
                LogError(context, _endpoint, ex);
                WriteError(context, 500, "An internal server error occurred while processing your request.");
            }
        }

        private void RequireMethod(string actual, string expected)
        {
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                throw new MethodNotAllowedException($"HTTP {actual} is not allowed on this endpoint. Expected {expected}.");
            }
        }

        private int ParseRequiredRouteInt(string key)
        {
            object raw = _routeData.Values[key];
            if (raw == null || !int.TryParse(raw.ToString(), out int value) || value <= 0)
            {
                throw new ArgumentException($"Invalid route parameter '{key}'.");
            }
            return value;
        }

        private static T ReadJsonBody<T>(HttpContext context) where T : class
        {
            context.Request.InputStream.Position = 0;
            using (var reader = new StreamReader(context.Request.InputStream))
            {
                string body = reader.ReadToEnd();
                if (string.IsNullOrWhiteSpace(body))
                {
                    return null;
                }
                try
                {
                    return JsonConvert.DeserializeObject<T>(body);
                }
                catch (JsonException)
                {
                    throw new ArgumentException("Invalid JSON request payload.");
                }
            }
        }

        private static List<string> ValidateEnquiry(EnquiryRequest req)
        {
            var errors = new List<string>();
            if (req == null)
            {
                errors.Add("Request body is required.");
                return errors;
            }
            if (string.IsNullOrWhiteSpace(req.Name)) errors.Add("Name is required.");
            if (string.IsNullOrWhiteSpace(req.Email) || !IsValidEmail(req.Email)) errors.Add("A valid email address is required.");
            if (string.IsNullOrWhiteSpace(req.Phone) || !IsValidPhone(req.Phone)) errors.Add("A valid phone number is required.");
            if (string.IsNullOrWhiteSpace(req.Category)) errors.Add("Category is required.");
            if (string.IsNullOrWhiteSpace(req.Message)) errors.Add("Enquiry message is required.");
            return errors;
        }

        private static List<string> ValidateEnrollment(EnrollmentRequest req)
        {
            var errors = new List<string>();
            if (req == null)
            {
                errors.Add("Request body is required.");
                return errors;
            }
            if (req.CourseId <= 0) errors.Add("Valid CourseId is required.");
            if (string.IsNullOrWhiteSpace(req.FullName)) errors.Add("Full name is required.");
            if (string.IsNullOrWhiteSpace(req.Email) || !IsValidEmail(req.Email)) errors.Add("A valid email address is required.");
            if (string.IsNullOrWhiteSpace(req.Mobile) || !IsValidPhone(req.Mobile)) errors.Add("A valid mobile number is required.");
            if (string.IsNullOrWhiteSpace(req.College)) errors.Add("College / institution name is required.");
            if (string.IsNullOrWhiteSpace(req.Role))
            {
                errors.Add("Your role is required.");
            }
            else
            {
                string role = req.Role.Trim();
                if (!string.Equals(role, "Student", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(role, "Other", StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add("Your role must be Student or Other.");
                }
                else if (string.Equals(role, "Other", StringComparison.OrdinalIgnoreCase) &&
                         string.IsNullOrWhiteSpace(req.CustomRole))
                {
                    errors.Add("Please specify your role.");
                }
            }
            if (string.IsNullOrWhiteSpace(req.StudyYear)) errors.Add("Year of study is required.");
            return errors;
        }

        private static bool IsValidEmail(string email)
        {
            try
            {
                var addr = new MailAddress(email.Trim());
                return addr.Address == email.Trim();
            }
            catch
            {
                return false;
            }
        }

        private static bool IsValidPhone(string phone)
        {
            string digits = Regex.Replace(phone ?? string.Empty, @"\D", "");
            return digits.Length >= 10 && digits.Length <= 15;
        }

        private static void WriteJson(HttpContext context, int statusCode, object payload)
        {
            context.Response.StatusCode = statusCode;
            context.Response.Write(JsonConvert.SerializeObject(payload, JsonSettings));
        }

        private static void WriteError(HttpContext context, int statusCode, string message)
        {
            WriteJson(context, statusCode, new { success = false, error = message, message });
        }

        private static void LogError(HttpContext context, string endpoint, Exception ex)
        {
            try
            {
                Trace.TraceError($"[{DateTime.UtcNow:O}] API '{endpoint}' error: {ex}");
                string appData = context.Server.MapPath("~/App_Data");
                if (!string.IsNullOrEmpty(appData))
                {
                    Directory.CreateDirectory(appData);
                    string logPath = Path.Combine(appData, "api-errors.log");
                    File.AppendAllText(logPath, $"[{DateTime.UtcNow:O}] [{endpoint}] {ex}{Environment.NewLine}");
                }
            }
            catch
            {
                // Avoid throwing inside logger
            }
        }

        private sealed class MethodNotAllowedException : Exception
        {
            public MethodNotAllowedException(string message) : base(message) { }
        }
    }
}
