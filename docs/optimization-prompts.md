# Optimization Phase Prompts

This document records the exact prompts provided by the user during the optimization phase of the `optimized-AI-feature` branch, focusing on adding a UI and optimizing AI and infrastructure usage.

### Prompt 1: Optimization and UI Requirements
> "Create a new Git branch named "optimized-AI-feature" from the main branch. In this new branch, perform the following tasks:
> 
> 1. Add MVC Project as UI Layer: Create a new ASP.NET MVC project to serve as the front-end user interface. This MVC project should consume and interact with the existing API that was developed in the main branch.
> 
> 2. Integrate with Main Branch API: Configure the MVC project to make HTTP calls to the API endpoints from the main branch. Ensure proper routing, authentication, and data binding between the MVC controllers/views and the API services.
> 
> 3. Code Optimization: Refactor and optimize the codebase to achieve the following specific objectives:
> 
>    - Reduce Tokens: If using LLM or AI-related code, implement token-efficient prompts and responses. Optimize API request payloads, compress data where possible, and implement request batching to minimize token consumption.
>    - Improve Accuracy: Review and enhance the accuracy of AI/ML predictions or outputs. 
>    - Use Native Methods: Identify areas where third-party libraries or custom implementations can be replaced with native framework functionalities to enhance maintainability and reduce dependencies.
>    - Improve Latency: Optimize system latency to achieve faster response times. This includes algorithmic optimization, asynchronous processing, and efficient query execution.
>    - Cache Enhancements: include in-memory caching (using MemoryCache), distributed caching if applicable, and HTTP response caching. Define appropriate cache expiration policies for different data types. Cache frequently accessed API responses seamlessly.
>    - API Resiliency: Implement resilience patterns like retry, circuit breaker, and timeout using tools like Polly."

### Prompt 2: Plan Approval
> "yes approved"

### Prompt 3: Wrap Up
> "push this to github and create a document for all the prompts I have given for optimization in this branch"
