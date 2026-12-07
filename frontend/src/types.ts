// Mirrors the DTOs returned by the .NET backend (camelCase JSON).

export type Role = "system" | "user" | "assistant";

export interface ChatMessage {
  id: string;
  role: Role;
  content: string;
  createdAt: string;
}

export interface ConversationSummary {
  id: string;
  title: string;
  model: string;
  createdAt: string;
  messageCount: number;
}

export interface Conversation {
  id: string;
  title: string;
  model: string;
  systemPrompt: string;
  createdAt: string;
  messages: ChatMessage[];
}

export interface SendMessageResponse {
  userMessage: ChatMessage;
  assistantMessage: ChatMessage;
}

export interface Health {
  status: "ok" | "degraded";
  ollamaReachable: boolean;
  ollamaUrl: string;
  defaultModel: string;
}

export interface CreateConversationRequest {
  title?: string;
  model?: string;
  systemPrompt?: string;
}

export interface AuthConfig {
  enabled: boolean;
  googleClientId: string;
}

export interface Me {
  email: string;
  name?: string;
  picture?: string;
}
