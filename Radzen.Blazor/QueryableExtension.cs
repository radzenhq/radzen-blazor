using Radzen;
using Radzen.Blazor;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Radzen
{
    /// <summary>
    /// Class QueryableExtension.
    /// </summary>
    public static class QueryableExtension
    {
        private const string ReflectionWarning = TrimMessages.DynamicLinqReflection;

        static readonly MethodInfo StringContains = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
        static readonly MethodInfo StringStartsWith = typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string)])!;
        static readonly MethodInfo StringEndsWith = typeof(string).GetMethod(nameof(string.EndsWith), [typeof(string)])!;
        static readonly MethodInfo StringToLower = typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;
        static readonly MethodInfo StringEqualsComparison = typeof(string).GetMethod(nameof(string.Equals), [typeof(string), typeof(StringComparison)])!;
        static readonly MethodInfo StringContainsComparison = typeof(string).GetMethod(nameof(string.Contains), [typeof(string), typeof(StringComparison)])!;
        static readonly MethodInfo StringStartsWithComparison = typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string), typeof(StringComparison)])!;
        static readonly MethodInfo StringEndsWithComparison = typeof(string).GetMethod(nameof(string.EndsWith), [typeof(string), typeof(StringComparison)])!;

        static Expression notNullCheck(Expression property) => Nullable.GetUnderlyingType(property.Type) != null || property.Type == typeof(string) ?
            Expression.Coalesce(property, property.Type == typeof(string) ? Expression.Constant(string.Empty) : Expression.Constant(null, property.Type)) : property;

        static bool IsNullOrEmptyOperator(FilterOperator filterOperator) =>
            filterOperator == FilterOperator.IsNull || filterOperator == FilterOperator.IsNotNull ||
            filterOperator == FilterOperator.IsEmpty || filterOperator == FilterOperator.IsNotEmpty;

        static Expression? EnumerableIsEmpty(Expression collection, Type? elementType, bool nullGuard)
        {
            if (elementType == null || !IsEnumerable(collection.Type))
            {
                return null;
            }

            var isEmpty = Expression.Not(Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), new Type[] { elementType }, collection));

            return nullGuard ? Expression.OrElse(Expression.Equal(collection, Expression.Constant(null, collection.Type)), isEmpty) : isEmpty;
        }

        static Expression EnumerableAnyOrAll(Expression collection, Type elementType, LambdaExpression predicate, bool all, bool nullGuard)
        {
            var anyOrAll = Expression.Call(typeof(Enumerable), all ? nameof(Enumerable.All) : nameof(Enumerable.Any), new Type[] { elementType }, collection, predicate);

            return nullGuard ? Expression.AndAlso(Expression.NotEqual(collection, Expression.Constant(null, collection.Type)), anyOrAll) : anyOrAll;
        }

        [RequiresUnreferencedCode(ReflectionWarning)]
        static IList? NormalizeFilterValues(object? value, Type targetType)
        {
            if (value is not IEnumerable enumerable || value is string)
            {
                return null;
            }

            var values = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(targetType))!;

            foreach (var item in enumerable)
            {
                if (item == null)
                {
                    continue;
                }

                if (targetType.IsInstanceOfType(item))
                {
                    values.Add(item);
                }
                else
                {
                    try
                    {
                        values.Add(targetType.IsEnum ? Enum.ToObject(targetType, item) :
                            Convert.ChangeType(item, targetType, CultureInfo.InvariantCulture));
                    }
                    catch (ArgumentException)
                    {
                    }
                    catch (InvalidCastException)
                    {
                    }
                    catch (FormatException)
                    {
                    }
                    catch (OverflowException)
                    {
                    }
                }
            }

            return values;
        }

        [RequiresUnreferencedCode(ReflectionWarning)]
        static Expression GetInExpression(Expression property, object? filterValue, bool negate)
        {
            var targetType = Nullable.GetUnderlyingType(property.Type) ?? property.Type;
            var values = NormalizeFilterValues(filterValue, targetType);

            if (values == null)
            {
                return Expression.Constant(true);
            }

            var constant = Expression.Constant(values, values.GetType());

            if (Nullable.GetUnderlyingType(property.Type) != null)
            {
                Expression contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new[] { targetType },
                    constant, Expression.Property(property, "Value"));

                return Expression.Condition(
                    Expression.Property(property, "HasValue"),
                    negate ? Expression.Not(contains) : contains,
                    Expression.Constant(negate, typeof(bool)));
            }

            Expression call = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new[] { targetType },
                constant, notNullCheck(property));

            return negate ? Expression.Not(call) : call;
        }

        /// <summary>
        /// Projects each element of a sequence into a collection of property values.
        /// </summary>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable Select(this IQueryable source, string propertyName)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(propertyName);

            var parameter = Expression.Parameter(source.ElementType, "x");

            var property = GetNestedPropertyExpression(parameter, propertyName);

            var lambda = Expression.Lambda(notNullCheck(property), parameter);

            var selectExpression = Expression.Call(typeof(Queryable),
                nameof(Queryable.Select), [source.ElementType, property.Type], source.Expression,
                    Expression.Quote(lambda));

            return source.Provider.CreateQuery(selectExpression);
        }

        /// <summary>
        /// Projects each element of a sequence into a collection of property values.
        /// </summary>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable Select(this IQueryable source, IEnumerable<string> propertyNames)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(propertyNames);

            var parameter = Expression.Parameter(source.ElementType, "x");

            var bindings = new List<MemberBinding>();
            var allProperties = source.ElementType.GetProperties();

            foreach (var property in allProperties.Where(p => propertyNames.Contains(p.Name)))
            {
                bindings.Add(Expression.Bind(property, Expression.Property(parameter, property)));
            }

            var body = Expression.MemberInit(Expression.New(source.ElementType), bindings);

            var delegateType = typeof(Func<,>).MakeGenericType(source.ElementType, source.ElementType);

            var lambda = Expression.Lambda(delegateType, body, parameter);

            var selectExpression = Expression.Call(typeof(Queryable),
                nameof(Queryable.Select), [source.ElementType, source.ElementType], source.Expression,
                    Expression.Quote(lambda));

            return source.Provider.CreateQuery(selectExpression);
        }

        /// <summary>
        /// Projects each element of a sequence into a collection of property values.
        /// </summary>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable<T> Select<T>(this IQueryable<T> source, IEnumerable<string> propertyNames)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(propertyNames);

            var parameter = Expression.Parameter(typeof(T), "x");

            var bindings = new List<MemberBinding>();
            var allProperties = typeof(T).GetProperties();

            foreach (var property in allProperties.Where(p => propertyNames.Contains(p.Name)))
            {
                bindings.Add(Expression.Bind(property, Expression.Property(parameter, property)));
            }

            var body = Expression.MemberInit(Expression.New(typeof(T)), bindings);

            var lambda = Expression.Lambda<Func<T, T>>(body, parameter);

            var selectExpression = Expression.Call(typeof(Queryable),
                nameof(Queryable.Select), [typeof(T), typeof(T)], source.Expression,
                    Expression.Quote(lambda));

            return source.Provider.CreateQuery<T>(selectExpression);
        }

        /// <summary>
        /// Projects each element of a sequence to an IEnumerable and flattens the resulting sequences into one sequence.
        /// </summary>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable SelectMany(this IQueryable source, string propertyName)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(propertyName);

            var parameter = Expression.Parameter(source.ElementType, "x");

            var property = GetNestedPropertyExpression(parameter, propertyName);

            var lambda = Expression.Lambda(notNullCheck(property), parameter);

            var returnElementType = property.Type.GetElementType() ??
                (property.Type.IsGenericType ? property.Type.GetGenericArguments()[0] : typeof(object));

            var enumerableType = typeof(IEnumerable<>).MakeGenericType(returnElementType);
            var delegateType = typeof(Func<,>).MakeGenericType(source.ElementType, enumerableType);
            lambda = Expression.Lambda(delegateType, lambda.Body, lambda.Parameters);

            var selectManyExpression = Expression.Call(typeof(Queryable),
                nameof(Queryable.SelectMany), [source.ElementType, returnElementType], source.Expression,
                    Expression.Quote(lambda));

            return source.Provider.CreateQuery(selectManyExpression);
        }

        /// <summary>
        /// Projects each element of a sequence to an IEnumerable and flattens the resulting sequences into one sequence.
        /// </summary>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable<GroupResult> GroupByMany<
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(this IQueryable<T> source, string[] properties)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(properties);

            var parameter = Expression.Parameter(source.ElementType, "x");
            var expressions = properties
                .Select(p => Expression.Lambda<Func<T, object>>(Expression.Convert(GetNestedPropertyExpression(parameter, p), typeof(object)), parameter))
                .ToArray();

            return GroupByMany(source, expressions, 0);
        }

        [RequiresUnreferencedCode(ReflectionWarning)]
        private static IQueryable<GroupResult> GroupByMany<
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(IQueryable<T> source, Expression<Func<T, object>>[] expressions, int index)
        {
            if (index < expressions.Length - 1)
            {
                // Intermediate level: use IQueryable GroupBy, then AsEnumerable to allow recursive C# calls
                return source.GroupBy(expressions[index])
                    .AsEnumerable()
                    .Select(g => new GroupResult
                    {
                        Key = g.Key,
                        Count = g.Count(),
                        Items = null,
                        Subgroups = GroupByMany(g.AsQueryable(), expressions, index + 1)
                    }).AsQueryable();
            }

            // Last (or only) level: pure IQueryable chain, no compilation or materialization
            return source.GroupBy(expressions[index]).Select(g => new GroupResult
            {
                Key = g.Key,
                Count = g.Count(),
                Items = g,
                Subgroups = null
            });
        }

        internal static string RemoveVariableReference(string expression)
        {
            // Regex pattern to match any variable reference in a lambda expression
            string pattern = @"^\s*\b\w+\b\s*=>\s*";  // Matches "it => " or similar

            // Remove the variable reference from the start
            expression = Regex.Replace(expression, pattern, "").Trim();

            // Remove remaining instances of the variable reference prefix (e.g., "it.")
            pattern = @"\b\w+\."; // Matches "it.", "x.", etc.
            expression = Regex.Replace(expression, pattern, "");

            return expression.Trim();
        }

        /// <summary>
        /// Sorts the elements of a sequence in ascending or descending order according to a key.
        /// </summary>
        /// <returns>A <see cref="IQueryable{T}"/> whose elements are sorted according to the specified <paramref name="selector"/>.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IOrderedQueryable<T> OrderBy<T>(this IQueryable<T> source, string? selector = null)
        {
            ArgumentNullException.ThrowIfNull(source);

            selector = $"{selector}";

            if (selector.Contains("=>", StringComparison.Ordinal))
            {
                var identifierName = selector.Split("=>")[0];

                selector = selector.Replace($"{identifierName}=>", "", StringComparison.Ordinal).Trim();

                string methodAsc = "OrderBy";
                string methodDesc = "OrderByDescending";

                Expression expression = source.Expression;

                foreach (var part in selector.Split(","))
                {
                    var lambda = ExpressionParser.ParseLambda<T>($"{identifierName.Trim()} => {part}");

                    expression = Expression.Call(
                        typeof(Queryable), part.Trim().ToLower(CultureInfo.InvariantCulture).Contains(" desc", StringComparison.Ordinal) ? methodDesc : methodAsc,
                        new Type[] { source.ElementType, lambda.ReturnType },
                        expression, Expression.Quote(lambda));

                    methodAsc = "ThenBy";
                    methodDesc = "ThenByDescending";
                }

                return (IOrderedQueryable<T>)source.Provider.CreateQuery(expression);
            }

            return (IOrderedQueryable<T>)OrderBy((IQueryable)source, selector);
        }

        /// <summary>
        /// Sorts the elements of a sequence in ascending or descending order according to a key.
        /// </summary>
        /// <returns>A <see cref="IQueryable"/> whose elements are sorted according to the specified <paramref name="selector"/>.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable OrderBy(this IQueryable source, string? selector = null)
        {
            ArgumentNullException.ThrowIfNull(source);

            selector = !string.IsNullOrEmpty(selector) && selector.Contains("=>", StringComparison.Ordinal)
                ? RemoveVariableReference(selector)
                : selector;

            var parameters = new ParameterExpression[] { Expression.Parameter(source.ElementType, "x") };
            var parameterExpression = parameters[0];

            Expression expression = source.Expression;

            string methodAsc = "OrderBy";
            string methodDesc = "OrderByDescending";

            foreach (var o in (selector ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                // Keep empty tokens so repeated spaces in dynamic keys survive reconstruction.
                string? name = null;
                StringBuilder? nameBuilder = null;
                var descending = false;
                var orderSet = false;
                foreach (var token in o.Trim().Split(' '))
                {
                    if (token.Trim() is not ("asc" or "desc"))
                    {
                        if (name is null)
                        {
                            name = token;
                        }
                        else
                        {
                            (nameBuilder ??= new StringBuilder(name)).Append(' ').Append(token);
                        }

                        continue;
                    }

                    if (orderSet)
                    {
                        continue;
                    }

                    orderSet = true;

                    // Compare the raw token to preserve the previous parser's whitespace behavior.
                    descending = !token.Equals("asc", StringComparison.OrdinalIgnoreCase);
                }

                if (nameBuilder is not null)
                {
                    name = nameBuilder.ToString();
                }

                name = name?.Trim();

                Expression property = !string.IsNullOrEmpty(name) && name != "x" && name != "it"
                    ? GetNestedPropertyExpression(parameterExpression, name)
                    : parameterExpression;

                expression = Expression.Call(
                    typeof(Queryable), descending ? methodDesc : methodAsc,
                    [source.ElementType, property.Type],
                    expression, Expression.Quote(Expression.Lambda(property, parameters)));

                methodAsc = "ThenBy";
                methodDesc = "ThenByDescending";
            }

            return source.Provider.CreateQuery(expression);
        }

        /// <summary>
        /// Returns the first element of a sequence, or a default value if the sequence contains no elements.
        /// </summary>
        /// <param name="source">The <see cref="IQueryable"/> to return the first element of.</param>
        /// <returns>default if source is empty; otherwise, the first element in source.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static dynamic FirstOrDefault(this IQueryable source)
        {
            ArgumentNullException.ThrowIfNull(source);
            var methodInfo = typeof(Queryable)
                .GetTypeInfo()
                .GetDeclaredMethods(nameof(Queryable.FirstOrDefault))
                .First(mi => mi.IsGenericMethod && mi.GetParameters().Length == 1)
                .MakeGenericMethod(source.ElementType);

            return source.Provider.Execute(Expression.Call(null, methodInfo, source.Expression))!;
        }

        /// <summary>
        /// Returns the last element of a sequence, or a default value if the sequence contains no elements.
        /// </summary>
        /// <param name="source">The <see cref="IQueryable"/> to return the last element of.</param>
        /// <returns>default if source is empty; otherwise, the last element in source.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static dynamic LastOrDefault(this IQueryable source)
        {
            ArgumentNullException.ThrowIfNull(source);
            var methodInfo = typeof(Queryable)
                .GetTypeInfo()
                .GetDeclaredMethods(nameof(Queryable.LastOrDefault))
                .First(mi => mi.IsGenericMethod && mi.GetParameters().Length == 1)
                .MakeGenericMethod(source.ElementType);

            return source.Provider.Execute(Expression.Call(null, methodInfo, source.Expression))!;
        }

        /// <summary>
        /// Converts the elements of an <see cref="IQueryable"/> to the specified type.
        /// </summary>
        /// <param name="source">The <see cref="IQueryable"/> that contains the elements to be converted.</param>
        /// <param name="type">The type to convert the elements of source to.</param>
        /// <returns>An <see cref="IQueryable"/> that contains each element of the source sequence converted to the specified type.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable Cast(this IQueryable source, Type type)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(type);

            var methodInfo = typeof(Queryable)
                .GetTypeInfo()
                .GetDeclaredMethods(nameof(Queryable.Cast))
                .First(mi => mi.IsGenericMethod && mi.GetParameters().Length == 1)
                .MakeGenericMethod(type);

            return source.Provider.CreateQuery(Expression.Call(null, methodInfo, source.Expression));
        }

        /// <summary>
        /// Sums the elements of an <see cref="IQueryable"/> using the specified type.
        /// </summary>
        /// <param name="source">The <see cref="IQueryable"/> that contains the elements to be summed.</param>
        /// <param name="type">The type to cast the elements of source to.</param>
        /// <returns>The result.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static dynamic Sum(this IQueryable source, Type type)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(type);

            var methodInfo = typeof(Queryable)
                .GetTypeInfo()
                .GetDeclaredMethods(nameof(Queryable.Sum))
                .First(mi => mi.GetParameters().Length == 1 && mi.ReturnType == type);

            return source.Provider.Execute(Expression.Call(null, methodInfo, source.Expression))!;
        }

        /// <summary>
        /// Calculates the average of the elements of an <see cref="IQueryable"/> using the specified type.
        /// </summary>
        /// <param name="source">The <see cref="IQueryable"/> that contains the elements to be used for average calculation.</param>
        /// <param name="type">The type to cast the elements of source to.</param>
        /// <returns>The result.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static dynamic Average(this IQueryable source, Type type)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(type);

            var methodInfo = typeof(Queryable)
                .GetTypeInfo()
                .GetDeclaredMethods(nameof(Queryable.Average))
                .First(mi =>
                    mi.GetParameters().Length == 1 &&
                    mi.GetParameters()[0].ParameterType.IsGenericType &&
                    mi.GetParameters()[0].ParameterType.GetGenericArguments()[0] == type &&
                    mi.ReturnType == type);

            return source.Provider.Execute(Expression.Call(null, methodInfo, source.Expression))!;
        }

        /// <summary>
        /// Gets the minimum value of elements of an <see cref="IQueryable"/> using the specified type.
        /// </summary>
        /// <param name="source">The <see cref="IQueryable"/> that contains the elements to be used to get the minimum value.</param>
        /// <param name="type">The type to cast the elements of source to.</param>
        /// <returns>The result.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static dynamic Min(this IQueryable source, Type type)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(type);

            var methodInfo = typeof(Queryable)
                .GetTypeInfo()
                .GetDeclaredMethods(nameof(Queryable.Min))
                .First(mi => mi.IsGenericMethod && mi.GetParameters().Length == 1)
                .MakeGenericMethod(type);

            return source.Provider.Execute(Expression.Call(null, methodInfo, source.Expression))!;
        }

        /// <summary>
        /// Gets the maximum value of elements of an <see cref="IQueryable"/> using the specified type.
        /// </summary>
        /// <param name="source">The <see cref="IQueryable"/> that contains the elements to be used to get the maximum value.</param>
        /// <param name="type">The type to cast the elements of source to.</param>
        /// <returns>The result.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static dynamic Max(this IQueryable source, Type type)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(type);

            var methodInfo = typeof(Queryable)
                .GetTypeInfo()
                .GetDeclaredMethods(nameof(Queryable.Max))
                .First(mi => mi.IsGenericMethod && mi.GetParameters().Length == 1)
                .MakeGenericMethod(type);

            return source.Provider.Execute(Expression.Call(null, methodInfo, source.Expression))!;
        }

        /// <summary>
        /// Returns distinct elements from a sequence by using the default equality comparer to compare values.
        /// </summary>
        /// <param name="source">The sequence to remove duplicate elements from.</param>
        /// <returns>An <see cref="IQueryable"/> that contains distinct elements from the source sequence.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable Distinct(this IQueryable source)
        {
            ArgumentNullException.ThrowIfNull(source);

            var distinctMethod = typeof(Queryable).GetTypeInfo()
                .GetDeclaredMethods(nameof(Queryable.Distinct))
                .FirstOrDefault(mi => mi.IsGenericMethod && mi.GetParameters().Length == 1)
                ?? throw new InvalidOperationException("Unable to locate Queryable.Distinct method.");

            return source.Provider.CreateQuery(Expression.Call(
                null,
                distinctMethod.MakeGenericMethod(source.ElementType),
                source.Expression));
        }

        /// <summary>
        /// Filters using the specified filter descriptors.
        /// </summary>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable Where(
            this IQueryable source,
            IEnumerable<FilterDescriptor> filters,
            LogicalFilterOperator logicalFilterOperator,
            FilterCaseSensitivity filterCaseSensitivity)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(filters);

            var whereMethod = typeof(QueryableExtension)
                .GetMethods()
                .First(m => m.Name == "Where" && m.IsGenericMethodDefinition && m.GetParameters().Any(p => p.ParameterType == typeof(IEnumerable<FilterDescriptor>)))
                .MakeGenericMethod(source.ElementType);

            var result = whereMethod.Invoke(null, new object[] { source, filters, logicalFilterOperator, filterCaseSensitivity }) as IQueryable;

            if (result == null)
            {
                throw new InvalidOperationException("Queryable.Where invocation returned null.");
            }

            return result;
        }

        /// <summary>
        /// Filters using the specified filter descriptors.
        /// </summary>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable<T> Where<T>(this IQueryable<T> source, IEnumerable<FilterDescriptor> filters,
            LogicalFilterOperator logicalFilterOperator, FilterCaseSensitivity filterCaseSensitivity)
        {
            ArgumentNullException.ThrowIfNull(source);

            if (filters == null)
            {
                return source;
            }

            var filterList = filters as ICollection<FilterDescriptor> ?? filters.ToList();

            if (filterList.Count == 0)
            {
                return source;
            }

            var parameter = Expression.Parameter(typeof(T), "x");
            Expression? combinedExpression = null;

            // Only an in-memory (LINQ-to-Objects) source can use OrdinalIgnoreCase string comparisons;
            // a provider such as EF Core can't translate them and needs the ToLower path.
            var inMemory = source is System.Linq.EnumerableQuery;

            foreach (var filter in filterList)
            {
                var expression = GetExpression<T>(parameter, filter, filterCaseSensitivity, filter.Type ?? typeof(object), inMemory, inMemory);
                if (expression == null)
                {
                    continue;
                }

                combinedExpression = combinedExpression == null
                    ? expression
                    : logicalFilterOperator == LogicalFilterOperator.And ?
                        Expression.AndAlso(combinedExpression, expression) :
                            Expression.OrElse(combinedExpression, expression);
            }

            if (combinedExpression == null)
            {
                return source;
            }

            var lambda = Expression.Lambda<Func<T, bool>>(combinedExpression!, parameter);

            return source.Where(lambda);
        }

        private const int MaxPropertyPathLength = 10;

        [RequiresUnreferencedCode(ReflectionWarning)]
        internal static Expression GetNestedPropertyExpression(Expression expression, string property, Type? type = null)
        {
            ArgumentNullException.ThrowIfNull(expression);
            if (string.IsNullOrWhiteSpace(property))
            {
                return Expression.Constant(null, typeof(object));
            }

            if (property.AsSpan().Count('.') >= MaxPropertyPathLength)
            {
                throw new InvalidOperationException("Property path is too long.");
            }

            var parts = property.Split(separator, 2);
            var currentPart = parts[0];

            static Expression BuildIsNull(Expression expr)
            {
                var underlying = Nullable.GetUnderlyingType(expr.Type);
                if (underlying != null)
                {
                    return Expression.Not(Expression.Property(expr, "HasValue"));
                }

                if (!expr.Type.IsValueType)
                {
                    return Expression.Equal(expr, Expression.Constant(null, expr.Type));
                }

                return Expression.Constant(false);
            }

            static Expression UnwrapNullableIfNeeded(Expression expr)
            {
                return Nullable.GetUnderlyingType(expr.Type) != null
                    ? Expression.Property(expr, "Value")
                    : expr;
            }

            static Expression AccessMember(Expression instance, string memberName)
            {
                var t = instance.Type;

                if (t.IsInterface)
                {
                    var declaring =
                        new[] { t }.Concat(t.GetInterfaces())
                            .FirstOrDefault(i => i.GetProperty(memberName) != null);

                    if (declaring == null)
                    {
                        throw new InvalidOperationException($"Member '{memberName}' not found on interface '{t}'.");
                    }

                    return Expression.Property(instance, declaring, memberName);
                }

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.FlattenHierarchy;

                PropertyInfo? prop;
                FieldInfo? field = null;

                try
                {
                    prop = t.GetProperty(memberName, flags | BindingFlags.IgnoreCase);
                    field = prop == null ? t.GetField(memberName, flags | BindingFlags.IgnoreCase) : null;
                }
                catch (AmbiguousMatchException)
                {
                    prop = t.GetProperty(memberName, flags);
                    field = prop == null ? t.GetField(memberName, flags) : null;

                    if (prop == null && field == null)
                    {
                        throw;
                    }
                }

                if (prop != null)
                {
                    return Expression.Property(instance, prop);
                }

                if (field != null)
                {
                    return Expression.Field(instance, field);
                }

                throw new ArgumentException($"'{memberName}' is not a member of type '{t}'", nameof(memberName));
            }

            static Expression NullPropagate(Expression parent, Expression accessed)
            {
                var isNull = BuildIsNull(parent);

                var whenNull = Expression.Default(accessed.Type);

                return Expression.Condition(isNull, whenNull, accessed);
            }

            // Skip null propagation for ParameterExpression (the root LINQ parameter is never null).
            // Adding a null check like `x == null ? default : x.Property` on the root parameter
            // causes EF Core to fail for keyless entity types (e.g. SQL views) because it cannot
            // translate `==` on entities without a primary key.
            var shouldNullPropagate = expression is not ParameterExpression;

            Expression member;

            var parentForAccess = UnwrapNullableIfNeeded(expression);

            if ((parentForAccess.Type.IsGenericType && typeof(IDictionary<,>).IsAssignableFrom(parentForAccess.Type.GetGenericTypeDefinition())) ||
                typeof(IDictionary).IsAssignableFrom(parentForAccess.Type) ||
                typeof(System.Data.DataRow).IsAssignableFrom(parentForAccess.Type))
            {
                var key = currentPart.Split('"')[1];
                var typeString = currentPart.Split('(')[0];

                var indexer =
                    typeof(System.Data.DataRow).IsAssignableFrom(parentForAccess.Type)
                        ? Expression.Property(parentForAccess, parentForAccess.Type.GetProperty("Item", new[] { typeof(string) })!, Expression.Constant(key))
                        : Expression.Property(parentForAccess, parentForAccess.Type.GetProperty("Item")!, Expression.Constant(key));

                var targetType =
                    parts.Length > 1
                        ? indexer.Type
                        : type
                            ?? Type.GetType(
                                typeString.EndsWith('?', StringComparison.Ordinal)
                                    ? $"System.Nullable`1[System.{typeString.TrimEnd('?')}]"
                                    : $"System.{typeString}"
                            )
                            ?? typeof(object);

                member = Expression.Convert(indexer, targetType);

                member = shouldNullPropagate ? NullPropagate(expression, member) : member;
            }

            else if (currentPart.Contains('[', StringComparison.Ordinal))
            {
                var indexStart = currentPart.IndexOf('[', StringComparison.Ordinal);
                var propertyName = currentPart.Substring(0, indexStart);
                var indexString = currentPart.Substring(indexStart + 1, currentPart.Length - indexStart - 2);

                var collection = AccessMember(parentForAccess, propertyName);
                collection = shouldNullPropagate ? NullPropagate(expression, collection) : collection;

                if (!int.TryParse(indexString, out var index))
                {
                    throw new ArgumentException($"Invalid index format: {indexString}");
                }

                var underlyingCollection = Nullable.GetUnderlyingType(collection.Type) != null
                    ? Expression.Property(collection, "Value")
                    : collection;

                Expression indexed;
                if (underlyingCollection.Type.IsArray)
                {
                    indexed = Expression.ArrayIndex(underlyingCollection, Expression.Constant(index));
                }
                else
                {
                    var itemProp = underlyingCollection.Type.GetProperty("Item");
                    if (itemProp == null)
                    {
                        throw new InvalidOperationException($"Type '{underlyingCollection.Type}' has no indexer 'Item'.");
                    }

                    indexed = Expression.Property(underlyingCollection, itemProp, Expression.Constant(index));
                }

                member = NullPropagate(collection, indexed);
            }
            else
            {
                var accessed = AccessMember(parentForAccess, currentPart);
                member = shouldNullPropagate ? NullPropagate(expression, accessed) : accessed;
            }

            if (parts.Length > 1)
            {
                return GetNestedPropertyExpression(member, parts[1], type);
            }

            return member;
        }

        [RequiresUnreferencedCode(ReflectionWarning)]
        [DynamicDependency("Contains", typeof(string))]
        [DynamicDependency("StartsWith", typeof(string))]
        [DynamicDependency("EndsWith", typeof(string))]
        [DynamicDependency("ToLower", typeof(string))]
        internal static Expression GetExpression<T>(ParameterExpression parameter, FilterDescriptor filter, FilterCaseSensitivity filterCaseSensitivity, Type type, bool useOrdinalIgnoreCaseStrings = false, bool inMemory = false)
        {
            Type? valueType = filter.FilterValue != null ? filter.FilterValue.GetType() : null;
            var isEnumerable = valueType != null && IsEnumerable(valueType) && valueType != typeof(string);

            Type? secondValueType = filter.SecondFilterValue != null ? filter.SecondFilterValue.GetType() : null;

            Expression p = !string.IsNullOrEmpty(filter.Property) ? GetNestedPropertyExpression(parameter, filter.Property, type) : Expression.Constant(null);

            var propertyName = !isEnumerable && !IsEnumerable(p.Type) ? (!string.IsNullOrWhiteSpace(filter.FilterProperty) ? filter.FilterProperty : filter.Property) : filter.Property;
            Expression property = !string.IsNullOrEmpty(propertyName) ? GetNestedPropertyExpression(parameter, propertyName, type) : Expression.Constant(null);

            Type? collectionItemType = !IsEnumerable(property.Type) ? null
                : property.Type.IsGenericType ? property.Type.GetGenericArguments()[0]
                : property.Type.IsArray ? property.Type.GetElementType()
                : null;

            var collectionElementType = collectionItemType;

            if (collectionItemType != null && string.IsNullOrEmpty(filter.FilterProperty) && IsNullOrEmptyOperator(filter.FilterOperator))
            {
                collectionItemType = null;
            }

            ParameterExpression? collectionItemTypeParameter = collectionItemType != null ? Expression.Parameter(collectionItemType, "x") : null;

            if (collectionItemType != null && filter.Property != filter.FilterProperty)
            {
                property = !string.IsNullOrEmpty(filter.FilterProperty)
                    ? GetNestedPropertyExpression(collectionItemTypeParameter!, filter.FilterProperty)
                    : collectionItemTypeParameter!;

                filter.FilterOperator = filter.FilterOperator == FilterOperator.In ? FilterOperator.Contains :
                    filter.FilterOperator == FilterOperator.NotIn ? FilterOperator.DoesNotContain : filter.FilterOperator;
            }

            var isEnum = !isEnumerable && (PropertyAccess.IsEnum(property.Type) || PropertyAccess.IsNullableEnum(property.Type));
            var caseInsensitive = property.Type == typeof(string) && !isEnumerable && filterCaseSensitivity == FilterCaseSensitivity.CaseInsensitive;

            // EF can't translate the StringComparison overloads, so only an in-memory source uses them.
            var useOrdinal = caseInsensitive && useOrdinalIgnoreCaseStrings;

            var isEnumerableProperty = IsEnumerable(property.Type) && property.Type != typeof(string);

            var constantValue = useOrdinal
                ? $"{filter.FilterValue}"
                : caseInsensitive
                ? $"{filter.FilterValue}".ToLowerInvariant()
                : isEnum && !isEnumerable && filter.FilterValue != null
                    ? Enum.ToObject(Nullable.GetUnderlyingType(property.Type) ?? property.Type, filter.FilterValue)
                    : filter.FilterValue;

            Type constantType;
            if (!isEnum && isEnumerable)
            {
                constantType = valueType ?? typeof(object);
            }
            else if (isEnumerableProperty)
            {
                constantType = valueType ?? property.Type;
            }
            else
            {
                constantType = property.Type;
            }

            if (constantValue == null && constantType.IsValueType && Nullable.GetUnderlyingType(constantType) == null)
            {
                constantType = typeof(object);
            }

            var constant = Expression.Constant(constantValue, constantType);

            var rawProperty = property;

            if (caseInsensitive && !isEnumerable && !useOrdinal)
            {
                property = Expression.Call(notNullCheck(property), StringToLower);
            }

            Expression? secondConstant = null;
            if (filter.SecondFilterValue != null)
            {
                var secondValue = useOrdinal
                    ? $"{filter.SecondFilterValue}"
                    : caseInsensitive
                    ? $"{filter.SecondFilterValue}".ToLowerInvariant()
                    : isEnum
                        ? Enum.ToObject(Nullable.GetUnderlyingType(property.Type) ?? property.Type, filter.SecondFilterValue)
                        : filter.SecondFilterValue;

                Type secondConstantType;
                if (secondValueType != null && !isEnum && IsEnumerable(secondValueType))
                {
                    secondConstantType = secondValueType;
                }
                else
                {
                    secondConstantType = property.Type;
                }

                if (secondValue == null && secondConstantType.IsValueType && Nullable.GetUnderlyingType(secondConstantType) == null)
                {
                    secondConstantType = typeof(object);
                }

                secondConstant = Expression.Constant(secondValue, secondConstantType);
            }

            Expression? OrdinalStringOp(FilterOperator op, Expression value)
            {
                var ordinal = Expression.Constant(StringComparison.OrdinalIgnoreCase);
                var target = notNullCheck(property);
                return op switch
                {
                    FilterOperator.Equals => Expression.Call(target, StringEqualsComparison, value, ordinal),
                    FilterOperator.NotEquals => Expression.Not(Expression.Call(target, StringEqualsComparison, value, ordinal)),
                    FilterOperator.Contains => Expression.Call(target, StringContainsComparison, value, ordinal),
                    FilterOperator.DoesNotContain => Expression.Not(Expression.Call(target, StringContainsComparison, value, ordinal)),
                    FilterOperator.StartsWith => Expression.Call(target, StringStartsWithComparison, value, ordinal),
                    FilterOperator.EndsWith => Expression.Call(target, StringEndsWithComparison, value, ordinal),
                    _ => null
                };
            }

            Expression? primaryExpression = filter.FilterOperator switch
            {
                FilterOperator.Equals => Expression.Equal(notNullCheck(property), constant),
                FilterOperator.NotEquals => Expression.NotEqual(notNullCheck(property), constant),
                FilterOperator.LessThan => Expression.LessThan(notNullCheck(property), constant),
                FilterOperator.LessThanOrEquals => Expression.LessThanOrEqual(notNullCheck(property), constant),
                FilterOperator.GreaterThan => Expression.GreaterThan(notNullCheck(property), constant),
                FilterOperator.GreaterThanOrEquals => Expression.GreaterThanOrEqual(notNullCheck(property), constant),
                FilterOperator.Contains => isEnumerable ?
                    Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new Type[] { property.Type }, constant, notNullCheck(property)) :
                         isEnumerableProperty ? 
                            Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new Type[] { collectionItemType! }, notNullCheck(property), constant) :
                                Expression.Call(notNullCheck(property), StringContains, constant),
                FilterOperator.In => isEnumerable &&
                                    isEnumerableProperty ?
                    Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), new Type[] { collectionItemType! },
                        Expression.Call(typeof(Enumerable), nameof(Enumerable.Intersect), new Type[] { collectionItemType! }, constant, notNullCheck(property))) :
                    isEnumerableProperty ? Expression.Constant(true) : GetInExpression(property, filter.FilterValue, false),
                FilterOperator.DoesNotContain => isEnumerable ?
                    Expression.Not(Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new Type[] { property.Type }, constant, notNullCheck(property))) :
                        isEnumerableProperty ?
                            Expression.Not(Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new Type[] { collectionItemType! }, notNullCheck(property), constant)) : 
                                Expression.Not(Expression.Call(notNullCheck(property), StringContains, constant)),
                FilterOperator.NotIn => isEnumerable &&
                                    isEnumerableProperty ?
                    Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), new Type[] { collectionItemType! },
                        Expression.Call(typeof(Enumerable), nameof(Enumerable.Except), new Type[] { collectionItemType! }, constant, notNullCheck(property))) :
                    isEnumerableProperty ? Expression.Constant(true) : GetInExpression(property, filter.FilterValue, true),
                FilterOperator.StartsWith => Expression.Call(notNullCheck(property), StringStartsWith, constant),
                FilterOperator.EndsWith => Expression.Call(notNullCheck(property), StringEndsWith, constant),
                FilterOperator.IsNull => Expression.Equal(rawProperty, Expression.Constant(null, rawProperty.Type)),
                FilterOperator.IsNotNull => Expression.NotEqual(rawProperty, Expression.Constant(null, rawProperty.Type)),
                FilterOperator.IsEmpty => EnumerableIsEmpty(rawProperty, collectionElementType, inMemory) ?? Expression.Equal(rawProperty, Expression.Constant(String.Empty)),
                FilterOperator.IsNotEmpty => EnumerableIsEmpty(rawProperty, collectionElementType, inMemory) is { } isEmpty ? Expression.Not(isEmpty) : Expression.NotEqual(rawProperty, Expression.Constant(String.Empty)),
                _ => null
            };

            if (useOrdinal && OrdinalStringOp(filter.FilterOperator, constant) is { } ordinalPrimary)
            {
                primaryExpression = ordinalPrimary;
            }

        if (collectionItemType != null && primaryExpression != null &&
            !(filter.FilterOperator == FilterOperator.In || filter.FilterOperator == FilterOperator.NotIn))
        {
            if (filter.Property != null)
            {
                primaryExpression = EnumerableAnyOrAll(GetNestedPropertyExpression(parameter, filter.Property), collectionItemType!,
                    Expression.Lambda(primaryExpression, collectionItemTypeParameter!), filter.CollectionFilterMode == CollectionFilterMode.All, inMemory);
            }
            }

        Expression? secondExpression = null;
            var secondIsNullOrEmptyOperator = filter.SecondFilterOperator == FilterOperator.IsNull
                || filter.SecondFilterOperator == FilterOperator.IsNotNull
                || filter.SecondFilterOperator == FilterOperator.IsEmpty
                || filter.SecondFilterOperator == FilterOperator.IsNotEmpty;

            if (secondConstant != null || secondIsNullOrEmptyOperator)
            {
                secondExpression = filter.SecondFilterOperator switch
                {
                    FilterOperator.Equals => Expression.Equal(notNullCheck(property), secondConstant!),
                    FilterOperator.NotEquals => Expression.NotEqual(notNullCheck(property), secondConstant!),
                    FilterOperator.LessThan => Expression.LessThan(notNullCheck(property), secondConstant!),
                    FilterOperator.LessThanOrEquals => Expression.LessThanOrEqual(notNullCheck(property), secondConstant!),
                    FilterOperator.GreaterThan => Expression.GreaterThan(notNullCheck(property), secondConstant!),
                    FilterOperator.GreaterThanOrEquals => Expression.GreaterThanOrEqual(notNullCheck(property), secondConstant!),
                    FilterOperator.Contains => Expression.Call(notNullCheck(property), StringContains, secondConstant!),
                    FilterOperator.DoesNotContain => Expression.Not(Expression.Call(notNullCheck(property), StringContains, secondConstant!)),
                    FilterOperator.In => secondValueType != null && IsEnumerable(secondValueType) && secondValueType != typeof(string) &&
                                        isEnumerableProperty ?
                        Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), new Type[] { collectionItemType! },
                            Expression.Call(typeof(Enumerable), nameof(Enumerable.Intersect), new Type[] { collectionItemType! }, secondConstant!, notNullCheck(property))) :
                        isEnumerableProperty ? Expression.Constant(true) : GetInExpression(property, filter.SecondFilterValue, false),
                    FilterOperator.NotIn => secondValueType != null && IsEnumerable(secondValueType) && secondValueType != typeof(string) &&
                                        isEnumerableProperty ?
                        Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), new Type[] { collectionItemType! },
                            Expression.Call(typeof(Enumerable), nameof(Enumerable.Except), new Type[] { collectionItemType! }, secondConstant!, notNullCheck(property))) :
                        isEnumerableProperty ? Expression.Constant(true) : GetInExpression(property, filter.SecondFilterValue, true),
                    FilterOperator.StartsWith => Expression.Call(notNullCheck(property), StringStartsWith, secondConstant!),
                    FilterOperator.EndsWith => Expression.Call(notNullCheck(property), StringEndsWith, secondConstant!),
                    FilterOperator.IsNull => Expression.Equal(rawProperty, Expression.Constant(null, rawProperty.Type)),
                    FilterOperator.IsNotNull => Expression.NotEqual(rawProperty, Expression.Constant(null, rawProperty.Type)),
                    FilterOperator.IsEmpty => EnumerableIsEmpty(rawProperty, collectionElementType, inMemory) ?? Expression.Equal(rawProperty, Expression.Constant(String.Empty)),
                    FilterOperator.IsNotEmpty => EnumerableIsEmpty(rawProperty, collectionElementType, inMemory) is { } secondIsEmpty ? Expression.Not(secondIsEmpty) : Expression.NotEqual(rawProperty, Expression.Constant(String.Empty)),
                    _ => null
                };

                if (useOrdinal && secondConstant != null && OrdinalStringOp(filter.SecondFilterOperator, secondConstant) is { } ordinalSecond)
                {
                    secondExpression = ordinalSecond;
                }
            }

        if (collectionItemType != null && secondExpression != null &&
            !(filter.SecondFilterOperator == FilterOperator.In || filter.SecondFilterOperator == FilterOperator.NotIn))
        {
            if (filter.Property != null)
            {
                secondExpression = EnumerableAnyOrAll(GetNestedPropertyExpression(parameter, filter.Property), collectionItemType!,
                    Expression.Lambda(secondExpression, collectionItemTypeParameter!), false, inMemory);
            }
            }

            if (primaryExpression != null && secondExpression != null)
            {
                return filter.LogicalFilterOperator switch
                {
                    LogicalFilterOperator.And => Expression.AndAlso(primaryExpression, secondExpression),
                    LogicalFilterOperator.Or => Expression.OrElse(primaryExpression, secondExpression),
                    _ => primaryExpression
                };
            }

            return primaryExpression!;
        }

        /// <summary>
        /// The linq filter operators
        /// </summary>
        internal static readonly IDictionary<FilterOperator, string> LinqFilterOperators = new Dictionary<FilterOperator, string>
        {
            {FilterOperator.Equals, "=="},
            {FilterOperator.NotEquals, "!="},
            {FilterOperator.LessThan, "<"},
            {FilterOperator.LessThanOrEquals, "<="},
            {FilterOperator.GreaterThan, ">"},
            {FilterOperator.GreaterThanOrEquals, ">="},
            {FilterOperator.StartsWith, "StartsWith"},
            {FilterOperator.EndsWith, "EndsWith"},
            {FilterOperator.Contains, "Contains"},
            {FilterOperator.DoesNotContain, "DoesNotContain"},
            {FilterOperator.In, "In"},
            {FilterOperator.NotIn, "NotIn"},
            {FilterOperator.IsNull, "=="},
            {FilterOperator.IsEmpty, "=="},
            {FilterOperator.IsNotNull, "!="},
            {FilterOperator.IsNotEmpty, "!="},
            {FilterOperator.Custom, ""}
        };

        /// <summary>
        /// The o data filter operators
        /// </summary>
        internal static readonly IDictionary<FilterOperator, string> ODataFilterOperators = new Dictionary<FilterOperator, string>
        {
            {FilterOperator.Equals, "eq"},
            {FilterOperator.NotEquals, "ne"},
            {FilterOperator.LessThan, "lt"},
            {FilterOperator.LessThanOrEquals, "le"},
            {FilterOperator.GreaterThan, "gt"},
            {FilterOperator.GreaterThanOrEquals, "ge"},
            {FilterOperator.StartsWith, "startswith"},
            {FilterOperator.EndsWith, "endswith"},
            {FilterOperator.Contains, "contains"},
            {FilterOperator.DoesNotContain, "contains"},
            {FilterOperator.IsNull, "eq"},
            {FilterOperator.IsEmpty, "eq"},
            {FilterOperator.IsNotNull, "ne"},
            {FilterOperator.IsNotEmpty, "ne"},
            {FilterOperator.In, "in"},
            {FilterOperator.NotIn, "in"},
            {FilterOperator.Custom, ""}
        };
        private static readonly char[] separator = new char[] { '.' };

        /// <summary>
        /// Converts to list.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <returns>IList.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IList ToList(IQueryable query)
        {
            ArgumentNullException.ThrowIfNull(query);

            var toListMethod = typeof(Enumerable).GetMethods()
                .FirstOrDefault(m => m.Name == nameof(Enumerable.ToList) && m.GetParameters().Length == 1)
                ?? throw new InvalidOperationException("Unable to locate Enumerable.ToList method.");

            var genericToList = toListMethod.MakeGenericMethod(query.ElementType);
            var result = genericToList.Invoke(null, new object[] { query });

            if (result is IList list)
            {
                return list;
            }

            throw new InvalidOperationException("Failed to convert queryable to list.");
        }

        /// <summary>
        /// Converts to filterstring.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="columns">The columns.</param>
        /// <returns>System.String.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static string ToFilterString<T>(this IEnumerable<RadzenDataGridColumn<T>> columns) where T : notnull
        {
            Func<RadzenDataGridColumn<T>, bool> canFilter = (c) => c.Filterable && c.FilterPropertyType != null &&
               (!(c.GetFilterValue() == null || (c.GetFilterValue() as string)?.Length == 0)
                || c.GetFilterOperator() == FilterOperator.IsNotNull || c.GetFilterOperator() == FilterOperator.IsNull
                || c.GetFilterOperator() == FilterOperator.IsEmpty || c.GetFilterOperator() == FilterOperator.IsNotEmpty)
               && c.GetFilterProperty() != null;

            Func<RadzenDataGridColumn<T>, bool> canFilterCustom = (c) => c.Filterable && c.FilterPropertyType != null &&
               (c.GetFilterOperator() == FilterOperator.Custom && c.GetCustomFilterExpression() != null)
               && c.GetFilterProperty() != null;

            var columnsToFilter = columns.Where(canFilter).ToList();
            var columnsWithCustomFilter = columns.Where(canFilterCustom).ToList();

            var grid = columns.FirstOrDefault()?.Grid;
            var gridLogicalFilterOperator = grid != null ? grid.LogicalFilterOperator : LogicalFilterOperator.And;
            var gridFilterCaseSensitivity = grid != null ? grid.FilterCaseSensitivity : FilterCaseSensitivity.Default;

            var serializer = new ExpressionSerializer();
            var filterExpression = "";

            if (columnsToFilter.Count > 0)
            {
                var filters = columnsToFilter.Select(c => new FilterDescriptor()
                {
                    Property = c.Property,
                    FilterProperty = c.FilterProperty,
                    Type = c.FilterPropertyType,
                    FilterValue = c.GetFilterValue(),
                    FilterOperator = c.GetFilterOperator(),
                    SecondFilterValue = c.GetSecondFilterValue(),
                    SecondFilterOperator = c.GetSecondFilterOperator(),
                    LogicalFilterOperator = c.GetLogicalFilterOperator(),
                    CollectionFilterMode = c.GetCollectionFilterMode()
                }).ToList();

                if (filters.Count > 0)
                {
                    var parameter = Expression.Parameter(typeof(T), columnsWithCustomFilter.Count > 0 ? "it" : "x");
                    Expression? combinedExpression = null;

                    foreach (var filter in filters)
                    {
                        var expression = GetExpression<T>(parameter, filter, gridFilterCaseSensitivity, filter.Type ?? typeof(object));
                        if (expression == null)
                        {
                            continue;
                        }

                        combinedExpression = combinedExpression == null
                            ? expression
                            : gridLogicalFilterOperator == LogicalFilterOperator.And ?
                                Expression.AndAlso(combinedExpression, expression) :
                                    Expression.OrElse(combinedExpression, expression);
                    }

                    if (combinedExpression != null)
                    {
                        filterExpression = serializer.Serialize(Expression.Lambda<Func<T, bool>>(combinedExpression, parameter));
                    }
                }

            }

            var customFilterExpression = "";

            if (columnsWithCustomFilter.Count > 0)
            {
                var expressions = columnsWithCustomFilter.Select(c => (c.GetCustomFilterExpression() ?? "").Replace(" or ", " || ", StringComparison.Ordinal).Replace(" and ", " && ", StringComparison.Ordinal)).Where(e => !string.IsNullOrEmpty(e)).ToList();
                customFilterExpression = string.Join($"{(gridLogicalFilterOperator == LogicalFilterOperator.And ? " && " : " || ")}", expressions);

                return !string.IsNullOrEmpty(filterExpression) && !string.IsNullOrEmpty(customFilterExpression) ?
                    $"{filterExpression} {(gridLogicalFilterOperator == LogicalFilterOperator.And ? " && " : " || ")} {customFilterExpression}" :
                        !string.IsNullOrEmpty(customFilterExpression) ? "it => " + customFilterExpression : filterExpression;
            }

            return filterExpression;
        }

        /// <summary>
        /// Converts a RadzenDataFilter to a Linq-compatibly filter string
        /// </summary>
        /// <typeparam name="T">The type that is being filtered</typeparam>
        /// <param name="dataFilter">The RadzenDataFilter component</param>
        /// <returns>A Linq-compatible filter string</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static string ToFilterString<T>(this RadzenDataFilter<T> dataFilter)
        {
            ArgumentNullException.ThrowIfNull(dataFilter);
            Func<CompositeFilterDescriptor, bool> canFilter = (c) => dataFilter.properties.Where(col => col.Property == c.Property).FirstOrDefault()?.FilterPropertyType != null &&
                           (!(c.FilterValue == null || (c.FilterValue as string)?.Length == 0)
                            || c.FilterOperator == FilterOperator.IsNotNull || c.FilterOperator == FilterOperator.IsNull
                            || c.FilterOperator == FilterOperator.IsEmpty || c.FilterOperator == FilterOperator.IsNotEmpty)
                           && c.Property != null;

            var applicableFilters = dataFilter.Filters.Concat(dataFilter.Filters.SelectManyRecursive(i => i.Filters ?? Enumerable.Empty<CompositeFilterDescriptor>())).Where(canFilter).ToList();

            if (applicableFilters.Count > 0)
            {
                var serializer = new ExpressionSerializer();

                var filterExpressions = new List<Expression>();

                var parameter = Expression.Parameter(typeof(T), "x");

                foreach (var filter in dataFilter.Filters)
                {
                    AddWhereExpression<T>(parameter, filter, ref filterExpressions, dataFilter.FilterCaseSensitivity);
                }

                Expression? combinedExpression = null;

                foreach (var expression in filterExpressions)
                {
                    combinedExpression = combinedExpression == null
                        ? expression
                        : dataFilter.LogicalFilterOperator == LogicalFilterOperator.And ?
                            Expression.AndAlso(combinedExpression, expression) :
                                Expression.OrElse(combinedExpression, expression);
                }

                if (combinedExpression != null)
                {
                    return serializer.Serialize(Expression.Lambda<Func<T, bool>>(combinedExpression, parameter));
                }
            }

            return "";
        }

        /// <summary>
        /// Converts a enumerable of CompositeFilterDescriptor to a Linq-compatibly filter string
        /// </summary>
        /// <typeparam name="T">The type that is being filtered</typeparam>
        /// <param name="filters">The enumerable of CompositeFilterDescriptor </param>
        /// <param name="logicalFilterOperator">The LogicalFilterOperator</param>
        /// <param name="filterCaseSensitivity">The FilterCaseSensitivity</param>
        /// <returns>A Linq-compatible filter string</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static string ToFilterString<T>(this IEnumerable<CompositeFilterDescriptor> filters,
            LogicalFilterOperator logicalFilterOperator = LogicalFilterOperator.And,
            FilterCaseSensitivity filterCaseSensitivity = FilterCaseSensitivity.Default)
        {
            ArgumentNullException.ThrowIfNull(filters);
            Func<CompositeFilterDescriptor, bool> canFilter = (c) =>
                           (!(c.FilterValue == null || (c.FilterValue as string)?.Length == 0)
                            || c.FilterOperator == FilterOperator.IsNotNull || c.FilterOperator == FilterOperator.IsNull
                            || c.FilterOperator == FilterOperator.IsEmpty || c.FilterOperator == FilterOperator.IsNotEmpty)
                           && c.Property != null;

            var applicableFilters = filters.Concat(filters.SelectManyRecursive(i => i.Filters ?? Enumerable.Empty<CompositeFilterDescriptor>())).Where(canFilter).ToList();

            if (applicableFilters.Count > 0)
            {
                var serializer = new ExpressionSerializer();

                var filterExpressions = new List<Expression>();

                var parameter = Expression.Parameter(typeof(T), "x");

                foreach (var filter in filters)
                {
                    AddWhereExpression<T>(parameter, filter, ref filterExpressions, filterCaseSensitivity);
                }

                Expression? combinedExpression = null;

                foreach (var expression in filterExpressions)
                {
                    combinedExpression = combinedExpression == null
                        ? expression
                        : logicalFilterOperator == LogicalFilterOperator.And ?
                            Expression.AndAlso(combinedExpression, expression) :
                                Expression.OrElse(combinedExpression, expression);
                }

                if (combinedExpression != null)
                {
                    return serializer.Serialize(Expression.Lambda<Func<T, bool>>(combinedExpression, parameter));
                }
            }

            return "";
        }

        static string? FormatEnumListODataFilter(Type propertyType, string property, object? filterValue, FilterOperator columnFilterOperator)
        {
            if (!PropertyAccess.IsEnum(propertyType) && !PropertyAccess.IsNullableEnum(propertyType))
            {
                return null;
            }

            if (filterValue is not IEnumerable values || filterValue is string
                || (columnFilterOperator != FilterOperator.In && columnFilterOperator != FilterOperator.NotIn))
            {
                return null;
            }

            var quoted = new List<string>();
            foreach (var item in values)
            {
                if (item == null)
                {
                    continue;
                }

                quoted.Add("'" + Convert.ChangeType(item, typeof(string), CultureInfo.InvariantCulture) + "'");
            }

            if (quoted.Count == 0)
            {
                return string.Empty;
            }

            var list = "(" + string.Join(",", quoted) + ")";
            return columnFilterOperator == FilterOperator.NotIn
                ? $"not({property} in {list})"
                : $"{property} in {list}";
        }

        /// <summary>
        /// Gets the column o data filter.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="column">The column.</param>
        /// <param name="filterValue">The specific value to filter by</param>
        /// <param name="columnFilterOperator">The operator used to compare to <paramref name="filterValue"/></param>
        /// <returns>System.String.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        internal static string GetColumnODataFilter<T>(RadzenDataGridColumn<T> column, object? filterValue, FilterOperator columnFilterOperator) where T : notnull
        {
        var filterProperty = column.GetFilterProperty();
        if (string.IsNullOrEmpty(filterProperty))
        {
            return string.Empty;
        }

        var property = filterProperty.Replace('.', '/');

            var odataFilterOperator = ODataFilterOperators[columnFilterOperator];

            if (column.Grid.FilterCaseSensitivity == FilterCaseSensitivity.CaseInsensitive && column.FilterPropertyType == typeof(string))
            {
                property = $"tolower({property})";
            }

            if (column.FilterPropertyType != null)
            {
                var enumListFilter = FormatEnumListODataFilter(column.FilterPropertyType, property, filterValue, columnFilterOperator);
                if (enumListFilter != null)
                {
                    return enumListFilter;
                }
            }

            var value = column.FilterPropertyType != null && IsEnumerable(column.FilterPropertyType) && column.FilterPropertyType != typeof(string)
                ? null
                : (string)Convert.ChangeType(filterValue is DateTimeOffset ?
                            ((DateTimeOffset)filterValue).UtcDateTime : filterValue is DateOnly ?
                                ((DateOnly)filterValue).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) :
                                    filterValue is Guid ? ((Guid)filterValue).ToString() : 
                                        filterValue!, typeof(string), CultureInfo.InvariantCulture);

            if (column.FilterPropertyType != null && (PropertyAccess.IsEnum(column.FilterPropertyType) || PropertyAccess.IsNullableEnum(column.FilterPropertyType)))
            {
                return $"{property} {odataFilterOperator} '{value}'";
            }
            else if (column.FilterPropertyType == typeof(string))
            {
                if (!string.IsNullOrEmpty(value) && columnFilterOperator == FilterOperator.Contains)
                {
                    return column.Grid.FilterCaseSensitivity == FilterCaseSensitivity.CaseInsensitive ?
                        $"contains({property}, tolower('{value}'))" :
                        $"contains({property}, '{value}')";
                }
                else if (!string.IsNullOrEmpty(value) && columnFilterOperator == FilterOperator.DoesNotContain)
                {
                    return column.Grid.FilterCaseSensitivity == FilterCaseSensitivity.CaseInsensitive ?
                        $"not(contains({property}, tolower('{value}')))" :
                        $"not(contains({property}, '{value}'))";
                }
                else if (!string.IsNullOrEmpty(value) && columnFilterOperator == FilterOperator.StartsWith)
                {
                    return column.Grid.FilterCaseSensitivity == FilterCaseSensitivity.CaseInsensitive ?
                        $"startswith({property}, tolower('{value}'))" :
                        $"startswith({property}, '{value}')";
                }
                else if (!string.IsNullOrEmpty(value) && columnFilterOperator == FilterOperator.EndsWith)
                {
                    return column.Grid.FilterCaseSensitivity == FilterCaseSensitivity.CaseInsensitive ?
                        $"endswith({property}, tolower('{value}'))" :
                        $"endswith({property}, '{value}')";
                }
                else if (!string.IsNullOrEmpty(value) && columnFilterOperator == FilterOperator.Equals)
                {
                    return column.Grid.FilterCaseSensitivity == FilterCaseSensitivity.CaseInsensitive ?
                        $"{property} eq tolower('{value}')" :
                        $"{property} eq '{value}'";
                }
                else if (!string.IsNullOrEmpty(value) && columnFilterOperator == FilterOperator.NotEquals)
                {
                    return column.Grid.FilterCaseSensitivity == FilterCaseSensitivity.CaseInsensitive ?
                        $"{property} ne tolower('{value}')" :
                        $"{property} ne '{value}'";
                }
                else if (columnFilterOperator == FilterOperator.IsNull || columnFilterOperator == FilterOperator.IsNotNull)
                {
                    return $"{property} {odataFilterOperator} null";
                }
                else if (columnFilterOperator == FilterOperator.IsEmpty || columnFilterOperator == FilterOperator.IsNotEmpty)
                {
                    return $"{property} {odataFilterOperator} ''";
                }
            }
            else if (IsEnumerable(column.FilterPropertyType) && column.FilterPropertyType != typeof(string))
            {
                var enumerableValue = ((IEnumerable)(filterValue != null ? filterValue : Enumerable.Empty<object>())).AsQueryable();

                var elementType = enumerableValue.ElementType;
                var isOData = column.Grid.IsOData();
                var isDateTimeElement = isOData && (elementType == typeof(DateTime) || elementType == typeof(DateTime?)
                    || elementType == typeof(DateTimeOffset) || elementType == typeof(DateTimeOffset?));
                var isDateOnlyElement = isOData && (elementType == typeof(DateOnly) || elementType == typeof(DateOnly?));

                Func<object, string> formatElement = item =>
                {
                    if (item is DateTimeOffset dto)
                    {
                        return dto.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
                    }

                    if (item is DateTime dt)
                    {
                        return dt.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
                    }

                    if (item is DateOnly d)
                    {
                        return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    }

                    return item?.ToString() ?? "";
                };

                var enumerableValueAsString = "(" + String.Join(",",
                        elementType == typeof(string) ? enumerableValue.Cast<string>().Select(i => $@"'{i}'").Cast<object>()
                        : (isDateTimeElement || isDateOnlyElement) ? enumerableValue.Cast<object>().Select(i => (object)formatElement(i))
                        : enumerableValue.Cast<object>()) + ")";

                var enumerableValueAsStringOrForAny = String.Join(" or ",
                    (enumerableValue.ElementType == typeof(string) ? enumerableValue.Cast<string>()
                        .Select(i => $@"i/{property} eq '{i}'").Cast<object>() : enumerableValue.Cast<object>().Select(i => $@"i/{property} eq {i}").Cast<object>()));

                if (enumerableValue.Cast<object>().Any() && columnFilterOperator == FilterOperator.Contains)
                {
                    if (isDateTimeElement || isDateOnlyElement)
                    {
                        return "(" + string.Join(" or ", enumerableValue.Cast<object>().Select(i => $"{property} eq {formatElement(i)}")) + ")";
                    }
                    return $"{property} in {enumerableValueAsString}";
                }
                else if (enumerableValue.Cast<object>().Any() && columnFilterOperator == FilterOperator.DoesNotContain)
                {
                    if (isDateTimeElement || isDateOnlyElement)
                    {
                        return "(" + string.Join(" and ", enumerableValue.Cast<object>().Select(i => $"{property} ne {formatElement(i)}")) + ")";
                    }
                    return $"not({property} in {enumerableValueAsString})";
                }
                else if (enumerableValue.Cast<object>().Any() && columnFilterOperator == FilterOperator.In)
                {
                    return $"{column.Property}/any(i:{enumerableValueAsStringOrForAny})";
                }
                else if (enumerableValue.Cast<object>().Any() && columnFilterOperator == FilterOperator.NotIn)
                {
                    return $"not({column.Property}/any(i: {enumerableValueAsStringOrForAny}))";
                }
            }
            else if (column != null && column.FilterPropertyType != null && PropertyAccess.IsNumeric(column.FilterPropertyType))
            {
                if (columnFilterOperator == FilterOperator.IsNull || columnFilterOperator == FilterOperator.IsNotNull)
                {
                    return $"{property} {odataFilterOperator} null";
                }
                else
                {
                    return $"{property} {odataFilterOperator} {value}";
                }
            }
            else if (column != null && (column.FilterPropertyType == typeof(bool) || column.FilterPropertyType == typeof(bool?)))
            {
                if (columnFilterOperator == FilterOperator.IsNull || columnFilterOperator == FilterOperator.IsNotNull)
                {
                    return $"{property} {odataFilterOperator} null";
                }
                else if (columnFilterOperator == FilterOperator.IsEmpty || columnFilterOperator == FilterOperator.IsNotEmpty)
                {
                    return $"{property} {odataFilterOperator} ''";
                }
                else
                {
                if (string.IsNullOrEmpty(value))
                {
                    return $"{property} {odataFilterOperator} null";
                }

                return $"{property} eq {value.ToLowerInvariant()}";
                }
            }
            else if (column != null && (column.FilterPropertyType == typeof(DateTime) ||
                    column.FilterPropertyType == typeof(DateTime?) ||
                    column.FilterPropertyType == typeof(DateTimeOffset) ||
                    column.FilterPropertyType == typeof(DateTimeOffset?) ||
                    column.FilterPropertyType == typeof(DateOnly) ||
                    column.FilterPropertyType == typeof(DateOnly?)))
            {
                if (columnFilterOperator == FilterOperator.IsNull || columnFilterOperator == FilterOperator.IsNotNull)
                {
                    return $"{property} {odataFilterOperator} null";
                }
                else if (columnFilterOperator == FilterOperator.IsEmpty || columnFilterOperator == FilterOperator.IsNotEmpty)
                {
                    return $"{property} {odataFilterOperator} ''";
                }
                else
                {
                    return $"{property} {odataFilterOperator} {(column.FilterPropertyType == typeof(DateOnly) || column.FilterPropertyType == typeof(DateOnly?) ? value : (value != null ? DateTime.Parse(value, CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind).ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) : ""))}";
                }
            }
            else if (column?.FilterPropertyType == typeof(Guid) || column?.FilterPropertyType == typeof(Guid?))
            {
                return $"{property} {odataFilterOperator} {value}";
            }

            return "";
        }

        /// <summary>
        /// Converts to odatafilterstring.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="columns">The columns.</param>
        /// <returns>System.String.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static string ToODataFilterString<T>(this IEnumerable<RadzenDataGridColumn<T>> columns) where T : notnull
        {
            var columnsWithFilter = GetFilterableColumns(columns);

            if (columnsWithFilter.Count > 0)
            {
                var gridLogicalFilterOperator = columns.FirstOrDefault()?.Grid?.LogicalFilterOperator;
                var gridBooleanOperator = gridLogicalFilterOperator == LogicalFilterOperator.And ? "and" : "or";

                var whereList = new List<string>();
                foreach (var column in columnsWithFilter)
                {
                    var property = column.GetFilterProperty().Replace('.', '/');

                    var value = column.GetFilterValue();
                    var secondValue = column.GetSecondFilterValue();

                    if (column.GetFilterOperator() == FilterOperator.Custom)
                    {
                        var customFilterExpression = column.GetCustomFilterExpression();
                        if (!string.IsNullOrEmpty(customFilterExpression))
                        {
                            whereList.Add(customFilterExpression);
                        }
                    }
                    else if (value != null || column.GetFilterOperator() == FilterOperator.IsNotNull || column.GetFilterOperator() == FilterOperator.IsNull
                        || column.GetFilterOperator() == FilterOperator.IsEmpty || column.GetFilterOperator() == FilterOperator.IsNotEmpty)
                    {
                        var linqOperator = ODataFilterOperators[column.GetFilterOperator()];
                        if (linqOperator == null)
                        {
                            linqOperator = "==";
                        }

                        var booleanOperator = column.LogicalFilterOperator == LogicalFilterOperator.And ? "and" : "or";

                        if (secondValue == null)
                        {
                            whereList.Add(column.GetColumnODataFilter());
                        }
                        else
                        {
                            whereList.Add($"({column.GetColumnODataFilter()} {booleanOperator} {column.GetColumnODataFilter(second: true)})");
                        }
                    }
                }

                return string.Join($" {gridBooleanOperator} ", whereList.Where(i => !string.IsNullOrEmpty(i)));
            }

            return "";
        }

        /// <summary>
        /// Gets if type is IEnumerable.
        /// </summary>
        public static bool IsEnumerable(Type? type)
        {
            return type != null && (typeof(IEnumerable).IsAssignableFrom(type) || typeof(IEnumerable<>).IsAssignableFrom(type)) && type != typeof(string);
        }

        /// <summary>
        /// Wheres the specified columns.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="source">The source.</param>
        /// <param name="columns">The columns.</param>
        /// <returns>IQueryable&lt;T&gt;.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable<T> Where<T>(this IQueryable<T> source, IEnumerable<RadzenDataGridColumn<T>> columns) where T : notnull
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(columns);

            Func<RadzenDataGridColumn<T>, bool> canFilter = (c) => c.Filterable && c.FilterPropertyType != null &&
               (!(c.GetFilterValue() == null || (c.GetFilterValue() as string)?.Length == 0)
                || c.GetFilterOperator() == FilterOperator.IsNotNull || c.GetFilterOperator() == FilterOperator.IsNull
                || c.GetFilterOperator() == FilterOperator.IsEmpty || c.GetFilterOperator() == FilterOperator.IsNotEmpty)
               && c.GetFilterProperty() != null;

            Func<RadzenDataGridColumn<T>, bool> canFilterCustom = (c) => c.Filterable && c.FilterPropertyType != null &&
               (c.GetFilterOperator() == FilterOperator.Custom && c.GetCustomFilterExpression() != null)
               && c.GetFilterProperty() != null;

            var columnsToFilter = columns.Where(canFilter).ToList();
            var grid = columns.FirstOrDefault()?.Grid;
            var gridLogicalFilterOperator = grid != null ? grid.LogicalFilterOperator : LogicalFilterOperator.And;
            var gridFilterCaseSensitivity = grid != null ? grid.FilterCaseSensitivity : FilterCaseSensitivity.Default;

            if (columnsToFilter.Count > 0)
            {
                source = source.Where(columnsToFilter.Select(c => new FilterDescriptor()
                {
                    Property = c.Property,
                    FilterProperty = c.FilterProperty,
                    Type = c.FilterPropertyType,
                    FilterValue = c.GetFilterValue(),
                    FilterOperator = c.GetFilterOperator(),
                    SecondFilterValue = c.GetSecondFilterValue(),
                    SecondFilterOperator = c.GetSecondFilterOperator(),
                    LogicalFilterOperator = c.GetLogicalFilterOperator(),
                    CollectionFilterMode = c.GetCollectionFilterMode()
                }), gridLogicalFilterOperator, gridFilterCaseSensitivity);
            }

            var columnsWithCustomFilter = columns.Where(canFilterCustom).ToList();

            if (columnsWithCustomFilter.Count > 0)
            {
                var expressions = columnsWithCustomFilter.Select(c => (c.GetCustomFilterExpression() ?? "").Replace(" or ", " || ", StringComparison.Ordinal).Replace(" and ", " && ", StringComparison.Ordinal)).Where(e => !string.IsNullOrEmpty(e)).ToList();
                source = expressions.Count > 0 ?
                    System.Linq.Dynamic.Core.DynamicExtensions.Where(source, "it => " + string.Join($"{(gridLogicalFilterOperator == LogicalFilterOperator.And ? " && " : " || ")}", expressions)) : source;
            }

            return source;
        }

        /// <summary>
        /// Wheres the specified filters.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="source">The source.</param>
        /// <param name="dataFilter">The DataFilter.</param>
        /// <returns>IQueryable&lt;T&gt;.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable<T> Where<T>(this IQueryable<T> source, RadzenDataFilter<T> dataFilter)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(dataFilter);

            Func<CompositeFilterDescriptor, bool> canFilter = (c) => dataFilter.properties.Where(col => col.Property == c.Property).FirstOrDefault()?.FilterPropertyType != null &&
               (!(c.FilterValue == null || (c.FilterValue as string)?.Length == 0)
                || c.FilterOperator == FilterOperator.IsNotNull || c.FilterOperator == FilterOperator.IsNull
                || c.FilterOperator == FilterOperator.IsEmpty || c.FilterOperator == FilterOperator.IsNotEmpty)
               && c.Property != null;

            var applicableFilters = dataFilter.Filters.Concat(dataFilter.Filters.SelectManyRecursive(i => i.Filters ?? Enumerable.Empty<CompositeFilterDescriptor>())).Where(canFilter).ToList();

            if (applicableFilters.Count > 0)
            {
                var filterExpressions = new List<Expression>();

                var parameter = Expression.Parameter(typeof(T), "x");

                foreach (var filter in dataFilter.Filters)
                {
                    AddWhereExpression<T>(parameter, filter, ref filterExpressions, dataFilter.FilterCaseSensitivity, source is EnumerableQuery);
                }

                Expression? combinedExpression = null;

                foreach (var expression in filterExpressions)
                {
                    combinedExpression = combinedExpression == null
                        ? expression
                        : dataFilter.LogicalFilterOperator == LogicalFilterOperator.And ?
                            Expression.AndAlso(combinedExpression, expression) :
                                Expression.OrElse(combinedExpression, expression);
                }

                if (combinedExpression != null)
                {
                    var lambda = Expression.Lambda<Func<T, bool>>(combinedExpression, parameter);
                    return source.Where(lambda);
                }
            }

            return source;
        }

        /// <summary>
        /// Wheres the specified filters.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <returns>IQueryable&lt;T&gt;.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable<T> Where<T>(this IQueryable<T> source, IEnumerable<CompositeFilterDescriptor> filters, LogicalFilterOperator logicalFilterOperator, FilterCaseSensitivity filterCaseSensitivity)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(filters);

            Func<CompositeFilterDescriptor, bool> canFilter = (c) =>
               (!(c.FilterValue == null || (c.FilterValue as string)?.Length == 0)
                || c.FilterOperator == FilterOperator.IsNotNull || c.FilterOperator == FilterOperator.IsNull
                || c.FilterOperator == FilterOperator.IsEmpty || c.FilterOperator == FilterOperator.IsNotEmpty
                || (c.Filters != null && c.Filters.Any()))
               && c.Property != null;

            var applicableFilters = filters.Where(canFilter).ToList();

            if (applicableFilters.Count > 0)
            {
                var filterExpressions = new List<Expression>();

                var parameter = Expression.Parameter(typeof(T), "x");

                foreach (var filter in filters)
                {
                    AddWhereExpression<T>(parameter, filter, ref filterExpressions, filterCaseSensitivity, source is EnumerableQuery);
                }

                Expression? combinedExpression = null;

                foreach (var expression in filterExpressions)
                {
                    combinedExpression = combinedExpression == null
                        ? expression
                        : logicalFilterOperator == LogicalFilterOperator.And ?
                            Expression.AndAlso(combinedExpression, expression) :
                                Expression.OrElse(combinedExpression, expression);
                }

                if (combinedExpression != null)
                {
                    var lambda = Expression.Lambda<Func<T, bool>>(combinedExpression, parameter);
                    return source.Where(lambda);
                }
            }

            return source;
        }

        [RequiresUnreferencedCode(ReflectionWarning)]
        private static void AddWhereExpression<T>(ParameterExpression parameter, CompositeFilterDescriptor filter, ref List<Expression> filterExpressions, FilterCaseSensitivity filterCaseSensitivity, bool inMemory = false)
        {
            if (filter.Filters != null)
            {
                var innerFilterExpressions = new List<Expression>();

                foreach (var f in filter.Filters)
                {
                    AddWhereExpression<T>(parameter, f, ref innerFilterExpressions, filterCaseSensitivity, inMemory);
                }

                if (innerFilterExpressions.Count > 0)
                {
                    Expression? combinedExpression = null;

                    foreach (var expression in innerFilterExpressions)
                    {
                        combinedExpression = combinedExpression == null
                            ? expression
                            : filter.LogicalFilterOperator == LogicalFilterOperator.And ?
                                Expression.AndAlso(combinedExpression, expression) :
                                    Expression.OrElse(combinedExpression, expression);
                    }

                    if (combinedExpression != null)
                    {
                        filterExpressions.Add(combinedExpression);
                    }
                }
            }
            else
            {
                if (filter.Property == null || filter.FilterOperator == null || (filter.FilterValue == null &&
                    filter.FilterOperator != FilterOperator.IsNull && filter.FilterOperator != FilterOperator.IsNotNull &&
                    filter.FilterOperator != FilterOperator.IsEmpty && filter.FilterOperator != FilterOperator.IsNotEmpty))
                {
                    return;
                }

                var f = new FilterDescriptor()
                {
                    Property = filter.Property,
                    FilterProperty = filter.FilterProperty,
                    FilterValue = filter.FilterValue,
                    FilterOperator = filter.FilterOperator.HasValue ? filter.FilterOperator.Value : default(FilterOperator),
                    LogicalFilterOperator = filter.LogicalFilterOperator,
                    Type = filter.Type
                };

                var expression = GetExpression<T>(parameter, f, filterCaseSensitivity, f.Type ?? typeof(object), false, inMemory);
                if (expression != null)
                {
                    filterExpressions.Add(expression);
                }
            }
        }

        /// <summary>
        /// Wheres the specified filters.
        /// </summary>
        /// <param name="source">The source.</param>
        /// <param name="property">The property.</param>
        /// <param name="value">The value.</param>
        /// <param name="op">The StringFilterOperator.</param>
        /// <param name="cs">The FilterCaseSensitivity.</param>
        /// <returns>IQueryable&lt;T&gt;.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static IQueryable Where(this IQueryable source, string property, string? value, StringFilterOperator op, FilterCaseSensitivity cs)
        {
            ArgumentNullException.ThrowIfNull(source);

            property ??= string.Empty;
            value ??= string.Empty;

            IQueryable result;

            if (!string.IsNullOrEmpty(value))
            {
                var ignoreCase = cs == FilterCaseSensitivity.CaseInsensitive;
                var parameter = Expression.Parameter(source.ElementType, "it");
                var inMemory = typeof(EnumerableQuery).IsAssignableFrom(source.GetType());

                Expression propertyExpression = parameter;

                if (!string.IsNullOrEmpty(property))
                {
                    propertyExpression = GetNestedPropertyExpression(parameter, property);
                }

                if (string.IsNullOrEmpty(property) && inMemory || 
                    propertyExpression != null && propertyExpression.Type != typeof(string))
                {
                    propertyExpression = Expression.Call(string.IsNullOrEmpty(property) && inMemory ? notNullCheck(parameter) : notNullCheck(propertyExpression), "ToString", Type.EmptyTypes);
                }

                // EF can't translate the StringComparison overloads, so only an in-memory source uses them.
                var useOrdinal = ignoreCase && inMemory;

                if (ignoreCase && !useOrdinal && propertyExpression != null)
                {
                    propertyExpression = Expression.Call(notNullCheck(propertyExpression!), "ToLower", Type.EmptyTypes);
                }

                var constantExpression = Expression.Constant(!ignoreCase || useOrdinal ? value : value.ToLower(CultureInfo.InvariantCulture), typeof(string));
                Expression? comparisonExpression = null;

                if (propertyExpression != null)
                {
                    if (useOrdinal)
                    {
                        var ordinal = Expression.Constant(StringComparison.OrdinalIgnoreCase);
                        var target = notNullCheck(propertyExpression);
                        comparisonExpression = op switch
                        {
                            StringFilterOperator.Contains => Expression.Call(target, StringContainsComparison, constantExpression, ordinal),
                            StringFilterOperator.StartsWith => Expression.Call(target, StringStartsWithComparison, constantExpression, ordinal),
                            StringFilterOperator.EndsWith => Expression.Call(target, StringEndsWithComparison, constantExpression, ordinal),
                            _ => Expression.Call(target, StringEqualsComparison, constantExpression, ordinal),
                        };
                    }
                    else
                    {
                        switch (op)
                        {
                            case StringFilterOperator.Contains:
                                comparisonExpression = Expression.Call(notNullCheck(propertyExpression), "Contains", null, constantExpression);
                                break;
                            case StringFilterOperator.StartsWith:
                                comparisonExpression = Expression.Call(notNullCheck(propertyExpression), "StartsWith", null, constantExpression);
                                break;
                            case StringFilterOperator.EndsWith:
                                comparisonExpression = Expression.Call(notNullCheck(propertyExpression), "EndsWith", null, constantExpression);
                                break;
                            default:
                                comparisonExpression = Expression.Equal(propertyExpression, constantExpression);
                                break;
                        }
                    }
                }

                var lambda = Expression.Lambda(comparisonExpression!, parameter);
                result = source.Provider.CreateQuery(Expression.Call(
                    typeof(Queryable),
                    "Where",
                    new Type[] { source.ElementType },
                    source.Expression,
                    lambda
                ));
            }
            else
            {
                result = source;
            }

            return result;
        }

        /// <summary>
        /// Converts to OData filter expression.
        /// </summary>
        /// <param name="dataFilter">The DataFilter.</param>
        /// <returns>System.String.</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static string ToODataFilterString<T>(this RadzenDataFilter<T> dataFilter)
        {
            ArgumentNullException.ThrowIfNull(dataFilter);
            Func<CompositeFilterDescriptor, bool> canFilter = (c) => dataFilter.properties.Where(col => col.Property == c.Property).FirstOrDefault()?.FilterPropertyType != null &&
               (!(c.FilterValue == null || (c.FilterValue as string)?.Length == 0)
                || c.FilterOperator == FilterOperator.IsNotNull || c.FilterOperator == FilterOperator.IsNull
                || c.FilterOperator == FilterOperator.IsEmpty || c.FilterOperator == FilterOperator.IsNotEmpty)
               && c.Property != null;

            var applicableFilters = dataFilter.Filters.Concat(dataFilter.Filters.SelectManyRecursive(i => i.Filters ?? Enumerable.Empty<CompositeFilterDescriptor>())).Where(canFilter).ToList();

            if (applicableFilters.Count > 0)
            {
                var filterExpressions = new List<string>();

                foreach (var filter in dataFilter.Filters)
                {
                    var ft = dataFilter.properties.Where(col => col.Property == filter.Property).FirstOrDefault()?.FilterPropertyType;
                    if (ft != null && ft != filter.Type)
                    {
                        filter.Type = ft;
                    }

                    AddODataExpression<T>(canFilter, filter, ref filterExpressions, dataFilter.LogicalFilterOperator, dataFilter.FilterCaseSensitivity);
                }

                return filterExpressions.Count > 0 ?
                    string.Join($" {dataFilter.LogicalFilterOperator.ToString().ToLower(CultureInfo.InvariantCulture)} ", filterExpressions)
                    : "";
            }
            return "";
        }

        /// <summary>
        /// Converts a enumerable of CompositeFilterDescriptor to a OData-compatibly filter string
        /// </summary>
        /// <param name="filters">The enumerable of CompositeFilterDescriptor </param>
        /// <param name="logicalFilterOperator">The LogicalFilterOperator</param>
        /// <param name="filterCaseSensitivity">The FilterCaseSensitivity</param>
        /// <returns>A OData-compatible filter string</returns>
        [RequiresUnreferencedCode(ReflectionWarning)]
        public static string ToODataFilterString<T>(this IEnumerable<CompositeFilterDescriptor> filters,
            LogicalFilterOperator logicalFilterOperator = LogicalFilterOperator.And,
            FilterCaseSensitivity filterCaseSensitivity = FilterCaseSensitivity.Default)
        {
            ArgumentNullException.ThrowIfNull(filters);
            Func<CompositeFilterDescriptor, bool> canFilter = (c) =>
               (!(c.FilterValue == null || (c.FilterValue as string)?.Length == 0)
                || c.FilterOperator == FilterOperator.IsNotNull || c.FilterOperator == FilterOperator.IsNull
                || c.FilterOperator == FilterOperator.IsEmpty || c.FilterOperator == FilterOperator.IsNotEmpty)
               && c.Property != null;

            var applicableFilters = filters.Concat(filters.SelectManyRecursive(i => i.Filters ?? Enumerable.Empty<CompositeFilterDescriptor>())).Where(canFilter).ToList();

            if (applicableFilters.Count > 0)
            {
                var filterExpressions = new List<string>();

                foreach (var filter in filters)
                {
                    AddODataExpression<T>(canFilter, filter, ref filterExpressions, logicalFilterOperator, filterCaseSensitivity);
                }

                return filterExpressions.Count > 0 ?
                    string.Join($" {logicalFilterOperator.ToString().ToLower(CultureInfo.InvariantCulture)} ", filterExpressions)
                    : "";
            }
            return "";
        }

        [RequiresUnreferencedCode(ReflectionWarning)]
        private static void AddODataExpression<T>(Func<CompositeFilterDescriptor, bool> canFilter,
            CompositeFilterDescriptor filter, ref List<string> filterExpressions, 
            LogicalFilterOperator logicalFilterOperator = LogicalFilterOperator.And,
            FilterCaseSensitivity filterCaseSensitivity = FilterCaseSensitivity.Default)
        {
            if (filter.Filters != null)
            {
                var innerFilterExpressions = new List<string>();

                foreach (var f in filter.Filters)
                {
                    AddODataExpression<T>(canFilter, f, ref innerFilterExpressions, logicalFilterOperator, filterCaseSensitivity);
                }

                if (innerFilterExpressions.Count > 0)
                {
                    filterExpressions.Add("(" + string.Join($" {filter.LogicalFilterOperator.ToString().ToLower(CultureInfo.InvariantCulture)} ", innerFilterExpressions) + ")");
                }
            }
            else
            {
                if (filter.Property == null || filter.FilterOperator == null || (filter.FilterValue == null &&
                    filter.FilterOperator != FilterOperator.IsNull && filter.FilterOperator != FilterOperator.IsNotNull))
                {
                    return;
                }

                var property = filter.Property.Replace('.', '/');

                var parameter = Expression.Parameter(typeof(T), "x");

                var propertyExpression = GetNestedPropertyExpression(parameter, filter.Property);

                if (propertyExpression == null)
                {
                    return;
                }

                var filterPropertyType = filter.Type ?? propertyExpression.Type;

                if (filterCaseSensitivity == FilterCaseSensitivity.CaseInsensitive && filterPropertyType == typeof(string))
                {
                    property = $"tolower({property})";
                }

                if (filter.FilterOperator == FilterOperator.StartsWith || filter.FilterOperator == FilterOperator.EndsWith
                    || filter.FilterOperator == FilterOperator.Contains || filter.FilterOperator == FilterOperator.DoesNotContain)
                {
                    if (IsEnumerable(filterPropertyType) && filterPropertyType != typeof(string) &&
                        (filter.FilterOperator == FilterOperator.Contains || filter.FilterOperator == FilterOperator.DoesNotContain))
                    {
                        var enumerableValue = ((IEnumerable)(filter.FilterValue != null ? filter.FilterValue : Enumerable.Empty<object>())).AsQueryable();
                        var firstItemType = enumerableValue.Cast<object>().Any() ? enumerableValue.FirstOrDefault().GetType() : typeof(object);

                        var enumerableValueAsString = "(" + String.Join(",",
                                (enumerableValue.ElementType == typeof(string) || firstItemType == typeof(string) ? enumerableValue.Cast<string>().Select(i => $@"'{i}'").Cast<object>() : enumerableValue.Cast<object>())) + ")";

                        if (enumerableValue.Cast<object>().Any() && filter.FilterOperator == FilterOperator.Contains)
                        {
                            filterExpressions.Add($"{property} in {enumerableValueAsString}");
                        }
                        else if (enumerableValue.Cast<object>().Any() && filter.FilterOperator == FilterOperator.DoesNotContain)
                        {
                            filterExpressions.Add($"not({property} in {enumerableValueAsString})");
                        }
                    }
                    else
                    {
                        var expression = filterCaseSensitivity == FilterCaseSensitivity.CaseInsensitive ?
                            $"{ODataFilterOperators[filter.FilterOperator.Value]}({property}, tolower('{filter.FilterValue}'))" :
                            $"{ODataFilterOperators[filter.FilterOperator.Value]}({property}, '{filter.FilterValue}')";

                        if (filter.FilterOperator == FilterOperator.DoesNotContain)
                        {
                            expression = $"not({expression})";
                        }

                        filterExpressions.Add(expression);
                    }
                }
                else
                {
                    if (IsEnumerable(filterPropertyType) && filterPropertyType != typeof(string))
                    {
                        return;
                    }

                    var value = $"{filter.FilterValue}";

                    if (filter.FilterOperator == FilterOperator.IsNull || filter.FilterOperator == FilterOperator.IsNotNull)
                    {
                        value = $"null";
                    }
                    else if (filter.FilterOperator == FilterOperator.IsEmpty || filter.FilterOperator == FilterOperator.IsNotEmpty)
                    {
                        value = $"''";
                    }
                    else if (filterPropertyType == typeof(string) || PropertyAccess.IsEnum(filterPropertyType) || PropertyAccess.IsNullableEnum(filterPropertyType))
                    {
                        value = $"'{value}'";
                    }
                    else if (filterPropertyType == typeof(DateTime) || filterPropertyType == typeof(DateTime?))
                    {
                        try
                        {
                            value = Convert.ToDateTime(filter.FilterValue, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
                        }
                        catch
                        {
                            //
                        }

                        value = $"{DateTime.Parse(value, CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind).ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)}";
                    }
                    else if (filterPropertyType == typeof(bool) || filterPropertyType == typeof(bool?))
                    {
                        value = value.ToLower(CultureInfo.InvariantCulture);
                    }

                    filterExpressions.Add($@"{property} {ODataFilterOperators[filter.FilterOperator.Value]} {value}");
                }
            }
        }

        /// <summary>
        /// Ases the o data enumerable.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="source">The source.</param>
        /// <returns>ODataEnumerable&lt;T&gt;.</returns>
        public static ODataEnumerable<T> AsODataEnumerable<T>(this IEnumerable<T> source)
        {
            return new ODataEnumerable<T>(source);
        }

        /// <summary>
        /// Selects the many recursive.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="source">The source.</param>
        /// <param name="selector">The selector.</param>
        /// <returns>IEnumerable&lt;T&gt;.</returns>
        public static IEnumerable<T> SelectManyRecursive<T>(this IEnumerable<T> source, Func<T, IEnumerable<T>> selector)
        {
            var result = source.SelectMany(selector);
            if (!result.Any())
            {
                return result;
            }
            return result.Concat(result.SelectManyRecursive(selector));
        }

        private static List<RadzenDataGridColumn<T>> GetFilterableColumns<
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(IEnumerable<RadzenDataGridColumn<T>> columns) where T : notnull
        {
            return columns
                .Where(c => c.Filterable
                    && c.FilterPropertyType != null
                    && (!(c.GetFilterValue() == null || (c.GetFilterValue() as string)?.Length == 0)
                        || !c.CanSetFilterValue()
                        || c.HasCustomFilter())
                    && c.GetFilterProperty() != null)
                .ToList();
        }
    }
}