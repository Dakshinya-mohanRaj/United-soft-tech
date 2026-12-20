using System;
using System.Collections.Generic;

namespace AILearningAssistant.Models
{
    public class DomainDto
    {
        public int DomainId { get; set; }
        public string DomainSlug { get; set; }
        public string DomainName { get; set; }
        public string Description { get; set; }
        public int CourseCount { get; set; }
    }

    public class CourseLevelDto
    {
        public int CourseLevelId { get; set; }
        public int CourseId { get; set; }
        public string LevelName { get; set; }
        public string DisplayLabel { get; set; }
        public int LevelOrder { get; set; }
        public string Duration { get; set; }
        public string Description { get; set; }
        public string Syllabus { get; set; }
        public string Prerequisites { get; set; }
        public string LearningOutcomes { get; set; }
        public string CourseUrl { get; set; }
        public string Fee { get; set; }
    }

    public class ModuleDto
    {
        public int ModuleId { get; set; }
        public int CourseId { get; set; }
        public int? CourseLevelId { get; set; }
        public int ModuleOrder { get; set; }
        public string ModuleName { get; set; }
        public string ModuleDescription { get; set; }
    }

    public class CourseDto
    {
        public int CourseId { get; set; }
        public int DomainId { get; set; }
        public string DomainName { get; set; }
        public string DomainSlug { get; set; }
        public string CourseName { get; set; }
        public string Description { get; set; }
        public string Duration { get; set; }
        public string SourceUrl { get; set; }
        public List<CourseLevelDto> SupportedLevels { get; set; } = new List<CourseLevelDto>();
    }

    public class CourseDetailDto
    {
        public int CourseId { get; set; }
        public int DomainId { get; set; }
        public string DomainName { get; set; }
        public string CourseName { get; set; }
        public int? CourseLevelId { get; set; }
        public string LevelName { get; set; }
        public string LevelDisplayLabel { get; set; }
        public string Duration { get; set; }
        public string Description { get; set; }
        public string Syllabus { get; set; }
        public string Prerequisites { get; set; }
        public string LearningOutcomes { get; set; }
        public string CourseUrl { get; set; }
        public string Fee { get; set; }
        public List<ModuleDto> Modules { get; set; } = new List<ModuleDto>();
        public List<CourseLevelDto> SupportedLevels { get; set; } = new List<CourseLevelDto>();
    }

    public class ConversationContextDto
    {
        public Guid ConversationId { get; set; }
        public int? SelectedDomainId { get; set; }
        public string SelectedDomainName { get; set; }
        public int? SelectedCourseId { get; set; }
        public string SelectedCourseName { get; set; }
        public int? SelectedLevelId { get; set; }
        public string SelectedLevelName { get; set; }
        public string CurrentStep { get; set; }
        public string LastUserMessage { get; set; }
        public string LastAssistantMessage { get; set; }
    }

    public class ButtonOptionDto
    {
        public string Type { get; set; }
        public string Label { get; set; }
        public string Value { get; set; }
        public int? Id { get; set; }
        public string Description { get; set; }
        public bool Primary { get; set; }
    }

    public class ChatRequest
    {
        public Guid? ConversationId { get; set; }
        public string Message { get; set; }
        public bool IsVoice { get; set; }
        public int? SelectedDomainId { get; set; }
        public int? SelectedCourseId { get; set; }
        public int? SelectedLevelId { get; set; }
    }

    public class InteractiveChatRequest
    {
        public Guid? ConversationId { get; set; }
        public string Action { get; set; }
        public int? DomainId { get; set; }
        public int? CourseId { get; set; }
        public int? LevelId { get; set; }
        public string Label { get; set; }
    }

    public class ChatResponse
    {
        public Guid ConversationId { get; set; }
        public string ReplyText { get; set; }
        public string ReplyHtml { get; set; }
        public string SpeakText { get; set; }
        public string UiAction { get; set; }
        public ConversationContextDto Context { get; set; }
        public List<ButtonOptionDto> Buttons { get; set; } = new List<ButtonOptionDto>();
        public List<DomainDto> Domains { get; set; } = new List<DomainDto>();
        public List<CourseDto> Courses { get; set; } = new List<CourseDto>();
        public List<CourseLevelDto> Levels { get; set; } = new List<CourseLevelDto>();
        public CourseDetailDto CourseDetail { get; set; }
    }

    public class EnquiryRequest
    {
        public Guid? ConversationId { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string Category { get; set; }
        public string Message { get; set; }
        public int? DomainId { get; set; }
        public string DomainName { get; set; }
        public int? CourseId { get; set; }
        public string CourseName { get; set; }
        public int? CourseLevelId { get; set; }
        public string LevelName { get; set; }
        public string SubmissionKey { get; set; }
    }

    public class EnquiryResponse
    {
        public bool Success { get; set; }
        public int EnquiryId { get; set; }
        public string Message { get; set; }
        public bool Duplicate { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class EnrollmentRequest
    {
        public Guid? ConversationId { get; set; }
        public int? DomainId { get; set; }
        public string DomainName { get; set; }
        public int CourseId { get; set; }
        public string CourseName { get; set; }
        public int? CourseLevelId { get; set; }
        public string LevelName { get; set; }
        public string Duration { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Mobile { get; set; }
        public string College { get; set; }
        public string Role { get; set; }
        public string CustomRole { get; set; }
        public string StudyYear { get; set; }
        public string AdditionalMessage { get; set; }
        public string SubmissionKey { get; set; }
    }

    public class EnrollmentResponse
    {
        public bool Success { get; set; }
        public int EnrollmentId { get; set; }
        public string EnrollmentReference { get; set; }
        public string Status { get; set; }
        public string Message { get; set; }
        public bool Duplicate { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
