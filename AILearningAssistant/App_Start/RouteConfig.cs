using System.Web.Routing;
using AILearningAssistant.Api;
using Microsoft.AspNet.FriendlyUrls;

namespace AILearningAssistant
{
    public static class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            // Register REST API routes BEFORE FriendlyUrls so /api/* requests are never redirected
            routes.Add("ApiDomains", new Route("api/domains", new AssistantApiRouteHandler("domains")));
            routes.Add("ApiDomainCourses", new Route("api/domains/{domainId}/courses", new AssistantApiRouteHandler("domain-courses")));
            routes.Add("ApiCourse", new Route("api/courses/{courseId}", new AssistantApiRouteHandler("course")));
            routes.Add("ApiCourseLevels", new Route("api/courses/{courseId}/levels", new AssistantApiRouteHandler("course-levels")));
            routes.Add("ApiCourseLevelDetail", new Route("api/courses/{courseId}/levels/{levelId}", new AssistantApiRouteHandler("course-level-detail")));
            routes.Add("ApiChat", new Route("api/chat", new AssistantApiRouteHandler("chat")));
            routes.Add("ApiChatInteractive", new Route("api/chat/interactive", new AssistantApiRouteHandler("chat-interactive")));
            routes.Add("ApiEnquiries", new Route("api/enquiries", new AssistantApiRouteHandler("enquiries")));
            routes.Add("ApiEnrollments", new Route("api/enrollments", new AssistantApiRouteHandler("enrollments")));

            var settings = new FriendlyUrlSettings();
            settings.AutoRedirectMode = RedirectMode.Permanent;
            routes.EnableFriendlyUrls(settings);
        }
    }
}
