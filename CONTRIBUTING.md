# Contributing to Rappelon API

Thank you for considering contributing to Rappelon API! This document provides guidelines and information for contributors.

## 🚀 Getting Started

### Prerequisites
- .NET 8.0 SDK
- Git
- Visual Studio 2022 or VS Code
- Gmail account for testing

### Setup Development Environment

1. **Fork and Clone**
   ```bash
   git clone https://github.com/your-username/rappelon-api.git
   cd rappelon-api
   ```

2. **Configure Environment**
   ```bash
   cp config.example.json config.json
   # Edit config.json with your Gmail credentials
   ```

3. **Install Dependencies**
   ```bash
   dotnet restore
   ```

4. **Run Tests**
   ```bash
   dotnet test
   ```

5. **Start Development Server**
   ```bash
   dotnet run
   ```

## 🏗️ Project Structure

```
Rappelon-api/
├── Controllers/
│   ├── EmailController.cs      # Email processing endpoints
│   └── ConfigController.cs     # Configuration management
├── Services/
│   └── EmailProcessor.cs       # Core email processing logic
├── Models/
│   └── Config.cs              # Configuration models
├── Properties/
│   └── launchSettings.json    # Launch configuration
├── Program.cs                 # Application entry point
├── config.example.json        # Configuration template
└── README.md                  # Project documentation
```

## 🔧 Development Guidelines

### Code Style
- Follow standard C# conventions
- Use meaningful variable and method names
- Add XML documentation for public methods
- Keep methods focused and small

### Commit Messages
Use conventional commit format:
```
type(scope): description

feat(email): add support for multiple folders
fix(config): resolve null reference exception
docs(readme): update setup instructions
```

Types: `feat`, `fix`, `docs`, `style`, `refactor`, `test`, `chore`

### Branch Naming
- Feature branches: `feature/description`
- Bug fixes: `fix/issue-description`
- Documentation: `docs/description`

## 🧪 Testing

### Manual Testing
1. Start the API: `dotnet run`
2. Send test emails to your configured Gmail account
3. Call the email check endpoint: `GET /api/email/check`
4. Verify labels and reminders are created

### API Testing
Use the included Swagger UI at `https://localhost:7198/swagger`

## 📦 Adding Features

### New Email Processors
1. Extend `EmailProcessor` class
2. Add new configuration options to `Config` class
3. Update `config.example.json`
4. Add corresponding API endpoints if needed

### New API Endpoints
1. Create new controller or extend existing ones
2. Follow REST conventions
3. Add appropriate error handling
4. Update Swagger documentation

## 🐛 Bug Reports

### Before Submitting
- Check existing issues
- Test with latest version
- Gather relevant information

### Bug Report Template
```
**Describe the bug**
Clear description of the issue

**To Reproduce**
Steps to reproduce the behavior

**Expected behavior**
What you expected to happen

**Environment:**
- OS: [e.g. Windows 11]
- .NET Version: [e.g. 8.0.411]
- Gmail Settings: [IMAP enabled, App Password used]

**Additional context**
Any other relevant information
```

## 💡 Feature Requests

### Feature Request Template
```
**Is your feature request related to a problem?**
Clear description of the problem

**Describe the solution you'd like**
Clear description of what you want to happen

**Describe alternatives you've considered**
Alternative solutions or features considered

**Additional context**
Any other context about the feature request
```

## 🔐 Security

### Reporting Security Issues
- DO NOT open public issues for security vulnerabilities
- Email security concerns to: [security-email]
- Include detailed reproduction steps

### Security Guidelines
- Never commit real credentials
- Use environment variables for sensitive data
- Follow OAuth 2.0 best practices
- Validate all input data

## 📋 Pull Request Process

1. **Fork** the repository
2. **Create** a feature branch from `main`
3. **Make** your changes
4. **Add** tests if applicable
5. **Update** documentation
6. **Commit** with conventional commit messages
7. **Push** to your fork
8. **Submit** a pull request

### PR Checklist
- [ ] Code follows project conventions
- [ ] Tests pass locally
- [ ] Documentation is updated
- [ ] Commit messages follow convention
- [ ] No sensitive data in commits

## 🏷️ Release Process

### Version Numbering
We use [Semantic Versioning](https://semver.org/):
- MAJOR: Breaking changes
- MINOR: New features (backward compatible)
- PATCH: Bug fixes (backward compatible)

### Release Steps
1. Update CHANGELOG.md
2. Update version in project file
3. Create release tag
4. Update documentation

## 📞 Getting Help

- **Discord**: [Project Discord] (if available)
- **GitHub Issues**: For bugs and feature requests
- **Email**: [maintainer-email] for general questions

## 🙏 Recognition

Contributors will be recognized in:
- README.md contributors section
- Release notes
- Project documentation

Thank you for contributing to Rappelon API! 🎉
