using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace SmartTodoList.Services
{
    public class ForgotPasswordRateLimiter : IForgotPasswordRateLimiter
    {
        private readonly ConcurrentDictionary<string, List<DateTime>> _ipAttempts = new();
        private readonly ConcurrentDictionary<string, List<DateTime>> _emailAttempts = new();
        private readonly object _lock = new();
        private static readonly TimeSpan WindowSize = TimeSpan.FromMinutes(15);
        private const int MaxAttempts = 5;

        public bool IsAllowed(string ipAddress, string email)
        {
            var now = DateTime.UtcNow;

            lock (_lock)
            {
                // Prune expired entries to prevent slowly accumulating memory growth
                PruneExpired(now);

                // Fetch or initialize attempts list for this IP
                var ipList = _ipAttempts.GetOrAdd(ipAddress, _ => new List<DateTime>());
                ipList.RemoveAll(t => now - t > WindowSize);

                // Fetch or initialize attempts list for this Email
                var emailList = _emailAttempts.GetOrAdd(email, _ => new List<DateTime>());
                emailList.RemoveAll(t => now - t > WindowSize);

                // Evaluate limits: If either threshold is breached, deny request
                if (ipList.Count >= MaxAttempts || emailList.Count >= MaxAttempts)
                {
                    return false;
                }

                // Add current timestamp for successful check
                ipList.Add(now);
                emailList.Add(now);
                return true;
            }
        }

        private void PruneExpired(DateTime now)
        {
            // Traverse active IP records
            foreach (var key in _ipAttempts.Keys.ToList())
            {
                if (_ipAttempts.TryGetValue(key, out var list))
                {
                    list.RemoveAll(t => now - t > WindowSize);
                    if (list.Count == 0)
                    {
                        _ipAttempts.TryRemove(key, out _);
                    }
                }
            }

            // Traverse active Email records
            foreach (var key in _emailAttempts.Keys.ToList())
            {
                if (_emailAttempts.TryGetValue(key, out var list))
                {
                    list.RemoveAll(t => now - t > WindowSize);
                    if (list.Count == 0)
                    {
                        _emailAttempts.TryRemove(key, out _);
                    }
                }
            }
        }
    }
}
