angular.module('virtoCommerce.contentModule')
    .controller('virtoCommerce.contentModule.editBlogController',
        [
            '$rootScope',
            '$scope',
            'virtoCommerce.contentModule.contentApi',
            'platformWebApp.dynamicProperties.api',
            'platformWebApp.bladeNavigationService',
            'platformWebApp.dialogService',
            'platformWebApp.dynamicProperties.dictionaryItemsApi',
            'platformWebApp.settings',
            'virtoCommerce.searchModule.searchIndexation',
            function ($rootScope,
                $scope,
                contentApi,
                dynamicPropertiesApi,
                bladeNavigationService,
                dialogService,
                dictionaryItemsApi,
                settings,
                searchApi
            ) {
                var blade = $scope.blade;
                blade.updatePermission = 'content:update';
                const mdFileExtension = '.md';

                blade.initialize = function() {
                    if (blade.isNew) {
                        fillMetadata({});
                    } else {
                        contentApi.getWithMetadata({
                                contentType: blade.contentType,
                                storeId: blade.storeId,
                                relativeUrl: getBlogBlobName()
                            },
                            fillMetadata,
                            function(error) { bladeNavigationService.setError('Error ' + error.status, blade); });
                    }
                };

                $scope.isNameCanBeUsed = (value) => {
                    // need while blade.origEntity not loaded 
                    if (!blade.isNew && !blade.origEntity) {
                        return true;
                    }
                    if (blade.origEntity && value === blade.origEntity.name) {
                        return true;
                    }
                    return !(blade.existedBlogsName && blade.existedBlogsName.includes(value));
                };

                $scope.validateName = (value) => {
                    var pattern = /[^0-9a-z -]/;
                    return !pattern.test(value);
                };

                function fillMetadata(data) {
                    dynamicPropertiesApi.search({ objectType: 'VirtoCommerce.ContentModule.Core.Model.FrontMatterHeaders', take: 200, skip: 0 },
                        function(results) {
                            fillDynamicProperties(data.metadata, results.results);
                            blade.origEntity = angular.copy(blade.currentEntity);
                            blade.isLoading = false;
                        },
                        function(error) { bladeNavigationService.setError('Error ' + error.status, blade); });
                }

                function fillDynamicProperties(metadata, props) {
                    _.each(props,
                        function(x) {
                            x.displayNames = undefined;
                            var metadataRecord = _.findWhere(metadata, { name: x.name });
                            if (metadataRecord && x.isMultilingual && !x.isDictionary) {
                                metadataRecord.values = _.pluck(metadataRecord.values, 'value');
                            }

                            x.values = metadataRecord ? metadataRecord.values : [];
                        });

                    blade.currentEntity.dynamicProperties = props;
                }

                $scope.saveWithMetadata = function() {

                    contentApi.saveWithMetadata({
                            contentType: blade.contentType,
                            storeId: blade.storeId,
                            folderUrl: blade.currentEntity.name
                        },
                        {
                            dynamicProperties: blade.currentEntity.dynamicProperties,
                            content: '',
                            name: getBlogBlobName()
                        },
                        function(data) {
                            blade.isLoading = false;
                            blade.origEntity = angular.copy(blade.currentEntity);
                            if (blade.isNew) {
                                updateSearchIndex();
                                $scope.bladeClose();
                                $rootScope.$broadcast("cms-statistics-changed", blade.storeId);
                            }

                            blade.parentBlade.refresh();
                        },
                        function(error) {
                            bladeNavigationService.setError('Error ' + error.status, $scope.blade);
                            blade.isLoading = false;
                        });
                };

                $scope.saveChanges = async function() {
                    blade.isLoading = true;
                    const parentUrl = blade.currentEntity.url;
                    const folderName = blade.currentEntity.name;

                    if (!parentUrl) {
                        $scope.saveWithMetadata();
                    } else {
                        if (blade.origEntity.name !== blade.currentEntity.name) {
                            let urlsToDelete = [];
                            let oldFilename = blade.origEntity.name + mdFileExtension;
                            // on Azure the url of the parent folder has no '/' at its end
                            const newUrl = `${blade.currentEntity.parentUrl.replace(/\/+$/, '')}/${encodeURIComponent(folderName)}`;
                            urlsToDelete.push(`${newUrl}/${encodeURIComponent(oldFilename)}`);
                            urlsToDelete.push(parentUrl);

                            $scope.saveWithMetadata();
                            await contentApi.copy({ srcPath: parentUrl, destPath: newUrl }).$promise;
                            await contentApi.delete({ contentType: blade.contentType, storeId: blade.storeId, urls: urlsToDelete }).$promise;

                            blade.parentBlade.refresh();
                        } else {
                            $scope.saveWithMetadata();
                        }
                    }
                };

                blade.deleteBlog = function() {
                    contentApi.delete({
                            contentType: blade.contentType,
                            storeId: blade.storeId,
                            urls: [blade.currentEntity.url]
                        },
                        function() {
                            $scope.bladeClose();
                            blade.parentBlade.refresh();
                        },
                        function(error) {
                            bladeNavigationService.setError('Error ' + error.status, $scope.blade);
                            blade.isLoading = false;
                        });
                };

                if (!blade.isNew) {
                    blade.toolbarCommands = [
                        {
                            name: "platform.commands.save",
                            icon: 'fa fa-save',
                            executeMethod: $scope.saveChanges,
                            canExecuteMethod: canSave,
                            permission: blade.updatePermission
                        },
                        {
                            name: "platform.commands.reset",
                            icon: 'fa fa-undo',
                            executeMethod: function() {
                                angular.copy(blade.origEntity, blade.currentEntity);
                            },
                            canExecuteMethod: isDirty,
                            permission: blade.updatePermission
                        }
                    ];
                }

                blade.toolbarCommands = blade.toolbarCommands || [];
                blade.toolbarCommands.push(
                    {
                        name: "content.commands.manage-metadata",
                        icon: 'fa fa-edit',
                        executeMethod: function() {
                            var newBlade = {
                                id: 'dynamicPropertyList',
                                objectType: 'VirtoCommerce.ContentModule.Core.Model.FrontMatterHeaders',
                                parentRefresh: function(props) { fillDynamicProperties(blade.currentEntity.dynamicProperties, props); },
                                controller: 'platformWebApp.dynamicPropertyListController',
                                template: '$(Platform)/Scripts/app/dynamicProperties/blades/dynamicProperty-list.tpl.html'
                            };
                            bladeNavigationService.showBlade(newBlade, blade);
                        },
                        canExecuteMethod: function() { return true; }
                    }
                );

                function getBlogBlobName() {
                    return blade.currentEntity.name + '/' + blade.currentEntity.name + mdFileExtension;
                }

                function isDirty() {
                    return !angular.equals(blade.currentEntity, blade.origEntity) && blade.hasUpdatePermission();
                }

                function canSave() {
                    return isDirty() && formScope && formScope.$valid;
                }

                blade.onClose = function(closeCallback) {
                    bladeNavigationService.showConfirmationIfNeeded(isDirty(), canSave(), blade, $scope.saveChanges, closeCallback, "content.dialogs.blog-save.title", "content.dialogs.blog-save.message");
                };

                function updateSearchIndex() {
                    var doc = { documentType: 'ContentFile' }
                    doc.documentId = btoa(`${blade.storeId}::/blogs/${getBlogBlobName()}`).replaceAll('=', '-');
                    doc.documentIds = [doc.documentId];
                    searchApi.index([doc], function (data) { });
                }

                var formScope;
                $scope.setForm = function(form) { $scope.formScope = formScope = form; };

                $scope.editDictionary = function(property) {
                    var newBlade = {
                        id: "propertyDictionary",
                        isApiSave: true,
                        currentEntity: property,
                        controller: 'platformWebApp.propertyDictionaryController',
                        template: '$(Platform)/Scripts/app/dynamicProperties/blades/property-dictionary.tpl.html',
                        onChangesConfirmedFn: function() {
                            dictionaryItemsApi.query({ id: property.objectType, propertyId: property.id }, getDictionaryValuesCallback);
                        }
                    };
                    bladeNavigationService.showBlade(newBlade, blade);
                };

                var getDictionaryValuesCallback;
                $scope.getDictionaryValues = function(property, callback) {
                    getDictionaryValuesCallback = callback;
                    dictionaryItemsApi.query({ id: property.objectType, propertyId: property.id }, callback);
                }

                $scope.languages = settings.getValues({ id: 'VirtoCommerce.Core.General.Languages' });

                blade.headIcon = 'fa fa-inbox';

                blade.initialize();
            }
        ]);
